using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TheLastEmpire.Network;

namespace TheLastEmpire
{
    [Serializable]
    public class TutorialConfig
    {
        public string version;
        public string gameTitle;
        public string defaultLanguage;
        public bool allowSkip;
        public bool autoStartOnNewGame;
        public TutorialStepData[] steps;
    }

    [Serializable]
    public class TutorialStepData
    {
        public string id;
        public int order;
        public string category;
        public string title;
        public string description;
        public string hintText;
        public string[] keyBindings;
        public string triggerCondition;
        public string completionEvent;
        public int targetCount;
        public string highlightUiTarget;
        public bool showInSafeZone;
        public bool isOptional;
        public bool coopOnly;
    }

    /// <summary>
    /// TutorialManager — Local-only, non-blocking, data-driven interactive Tutorial controller.
    /// Loads Assets/Resources/Tutorial/tutorial_steps.json, persists completion/skip in PlayerPrefs,
    /// supports first-launch NotificationHUD prompt, out-of-order action memory, and Co-op safety.
    /// </summary>
    public class TutorialManager : MonoBehaviour
    {
        public static TutorialManager Instance { get; private set; }

        public const string PrefCompleted = "TLE_Tutorial_Completed";
        public const string PrefSkipped = "TLE_Tutorial_Skipped";
        public const int TutorialWorldSeed = 77701;
        public const string TutorialDistrictId = "District_TUT_TrainingZone";
        public const string TutorialCharacterId = "VANGUARD";
        private const string PrefStepPrefix = "TLE_Tutorial_Step_";
        private const string JsonResourcePath = "Tutorial/tutorial_steps";

        /// <summary>
        /// Set true by MainMenuManager when player clicks PLAY on the first-launch tutorial prompt
        /// or selects Tutorial from SelectMode_HUD.
        /// </summary>
        public static bool PendingAutoStartTutorial { get; set; } = false;

        /// <summary>
        /// When true, ignores previously saved step flags so Tutorial replays cleanly from Step 1.
        /// </summary>
        public static bool PendingReplayReset { get; set; } = false;

        /// <summary>
        /// Prepares Tutorial mode for either first-launch or replay from SelectMode_HUD.
        /// </summary>
        public static void PrepareStartOrReplayTutorial()
        {
            GameModeManager.SetMode(GameMode.Tutorial);
            PendingAutoStartTutorial = true;
            PendingReplayReset = true;
        }

        /// <summary>
        /// True while running the dedicated Solo 3x3 (9-tile) Tutorial Sandbox.
        /// Always false in Multiplayer/Co-op and in Survival/Story modes so normal worlds are never restricted.
        /// </summary>
        public static bool IsTutorialSandboxActive =>
            !EmpireNetworkManager.IsMultiplayer &&
            (PendingAutoStartTutorial ||
             GameModeManager.IsTutorial ||
             (Instance != null && Instance._isTutorialSandboxSession));

        public static bool IsCompleted => PlayerPrefs.GetInt(PrefCompleted, 0) == 1;
        public static bool IsSkipped => PlayerPrefs.GetInt(PrefSkipped, 0) == 1;
        public static bool HasCompletedOrSkipped => IsCompleted || IsSkipped;
        public static bool ShouldPromptFirstLaunchTutorial => !HasCompletedOrSkipped;

        private static bool _sceneHookRegistered = false;

        private TutorialConfig _config;
        private readonly List<TutorialStepData> _requiredSteps = new List<TutorialStepData>();
        private readonly List<TutorialStepData> _optionalSteps = new List<TutorialStepData>();
        private readonly HashSet<string> _completedStepIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _performedRetroactiveEvents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private bool _isActive = false;
        private bool _isTutorialSandboxSession = false;
        private int _currentRequiredIndex = -1;
        private float _currentStepProgress = 0f;

        // Track Fire + Reload separately for tut_04_weapons_combat (prevents soft-locks)
        private bool _hasFiredWeapon = false;
        private bool _hasReloadedWeapon = false;
        private int _meleeSwingCount = 0;

        // Track local movement distance & initial stage coords
        private Vector3 _lastLocalPlayerPos;
        private bool _hasLastPlayerPos = false;
        private bool _hasRecordedInitialStage = false;
        private int _initialStageX = int.MinValue;
        private int _initialStageY = int.MinValue;

        // Contextual optional tip tracking
        private TutorialStepData _activeOptionalStep;
        private float _contextPollTimer = 0f;
        private float _optionalAutoDismissTimer = -1f;

        public bool IsTutorialActive => _isActive;
        public bool AllowSkip => _config == null || _config.allowSkip;
        public TutorialStepData CurrentStep => (_isActive && _currentRequiredIndex >= 0 && _currentRequiredIndex < _requiredSteps.Count)
            ? _requiredSteps[_currentRequiredIndex]
            : null;
        public TutorialStepData ActiveOptionalStep => _activeOptionalStep;
        public int CurrentRequiredNumber => _currentRequiredIndex + 1;
        public int TotalRequiredCount => _requiredSteps.Count;
        public int CurrentProgressInt => Mathf.FloorToInt(_currentStepProgress);
        public int CurrentTargetCount => CurrentStep != null ? Mathf.Max(1, CurrentStep.targetCount) : 1;
        public bool HasFiredInCombatStep => _hasFiredWeapon;
        public bool HasReloadedInCombatStep => _hasReloadedWeapon;

        public event Action OnTutorialStateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (!_sceneHookRegistered)
            {
                _sceneHookRegistered = true;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            EnsureInitializedForScene(SceneManager.GetActiveScene().name);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInitializedForScene(scene.name);
        }

        private static bool IsGameplayScene(string sceneName)
        {
            return string.Equals(sceneName, "Gameplay_3D", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(sceneName, "Gameplay", StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureInitializedForScene(string sceneName)
        {
            if (!IsGameplayScene(sceneName))
            {
                if (Instance != null)
                {
                    Instance.StopForNonGameplayScene();
                }
                return;
            }

            if (Instance == null)
            {
                GameObject go = new GameObject("[TutorialManager]");
                Instance = go.AddComponent<TutorialManager>();
                DontDestroyOnLoad(go);
            }

            Instance.OnEnteredGameplayScene();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadConfig();
        }

        private void OnDestroy()
        {
            UnsubscribeWorldEvents();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void LoadConfig()
        {
            _requiredSteps.Clear();
            _optionalSteps.Clear();

            TextAsset jsonAsset = Resources.Load<TextAsset>(JsonResourcePath);
            if (jsonAsset == null || string.IsNullOrWhiteSpace(jsonAsset.text))
            {
                Debug.LogWarning($"[TutorialManager] Missing tutorial config at Resources/{JsonResourcePath}.json");
                return;
            }

            _config = JsonUtility.FromJson<TutorialConfig>(jsonAsset.text);
            if (_config == null || _config.steps == null) return;

            List<TutorialStepData> sorted = new List<TutorialStepData>(_config.steps);
            sorted.Sort((a, b) => a.order.CompareTo(b.order));

            for (int i = 0; i < sorted.Count; i++)
            {
                TutorialStepData step = sorted[i];
                if (step == null || string.IsNullOrEmpty(step.id)) continue;

                if (step.isOptional || step.coopOnly)
                {
                    _optionalSteps.Add(step);
                }
                else
                {
                    _requiredSteps.Add(step);
                }
            }
        }

        private void LoadSavedStepFlags()
        {
            _completedStepIds.Clear();
            if (_config == null || _config.steps == null) return;

            for (int i = 0; i < _config.steps.Length; i++)
            {
                TutorialStepData step = _config.steps[i];
                if (step != null && !string.IsNullOrEmpty(step.id))
                {
                    if (PlayerPrefs.GetInt(PrefStepPrefix + step.id, 0) == 1)
                    {
                        _completedStepIds.Add(step.id);
                    }
                }
            }
        }

        private void StopForNonGameplayScene()
        {
            UnsubscribeWorldEvents();
            _isActive = false;
            _isTutorialSandboxSession = false;
            _activeOptionalStep = null;
            _hasLastPlayerPos = false;
            _hasRecordedInitialStage = false;
            if (TutorialHUD.Instance != null)
            {
                TutorialHUD.Instance.HideAll();
            }
            OnTutorialStateChanged?.Invoke();
        }

        private void OnEnteredGameplayScene()
        {
            if (_config == null) LoadConfig();
            if (PendingReplayReset)
            {
                _completedStepIds.Clear();
                PendingReplayReset = false;
            }
            else
            {
                LoadSavedStepFlags();
            }

            _hasLastPlayerPos = false;
            _hasRecordedInitialStage = false;
            _initialStageX = int.MinValue;
            _initialStageY = int.MinValue;
            _activeOptionalStep = null;
            _optionalAutoDismissTimer = -1f;
            _performedRetroactiveEvents.Clear();
            _hasFiredWeapon = false;
            _hasReloadedWeapon = false;
            _meleeSwingCount = 0;

            bool shouldStart = PendingAutoStartTutorial ||
                               (GameModeManager.IsTutorial && !EmpireNetworkManager.IsMultiplayer);
            _isTutorialSandboxSession = shouldStart && !EmpireNetworkManager.IsMultiplayer;
            PendingAutoStartTutorial = false;

            if (!shouldStart)
            {
                _isActive = false;
                if (TutorialHUD.Instance != null) TutorialHUD.Instance.HideAll();
                // Still allow Co-op revive tip if not yet acknowledged in Multiplayer
                TryTriggerCoopTipIfNeeded();
                return;
            }

            StartTutorialSession();
        }

        public void StartTutorialSession()
        {
            if (_config == null) LoadConfig();
            if (_requiredSteps.Count == 0) return;

            SubscribeWorldEvents();
            _isActive = true;
            _currentRequiredIndex = -1;
            _currentStepProgress = 0f;

            TutorialHUD.GetOrCreate();
            AdvanceToNextIncompleteRequiredStep();
            TryTriggerCoopTipIfNeeded();
            OnTutorialStateChanged?.Invoke();
        }

        private void SubscribeWorldEvents()
        {
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= HandleWorldStageChanged;
                WorldMapManager.Instance.OnStageChanged += HandleWorldStageChanged;

                if (WorldMapManager.Instance.IsWorldInitialized)
                {
                    _hasRecordedInitialStage = true;
                    _initialStageX = WorldMapManager.Instance.CurrentPlayerX;
                    _initialStageY = WorldMapManager.Instance.CurrentPlayerY;
                }
            }
        }

        private void UnsubscribeWorldEvents()
        {
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= HandleWorldStageChanged;
            }
        }

        private void HandleWorldStageChanged(int newX, int newY)
        {
            if (!_hasRecordedInitialStage)
            {
                _hasRecordedInitialStage = true;
                _initialStageX = newX;
                _initialStageY = newY;
                return;
            }

            if (newX != _initialStageX || newY != _initialStageY)
            {
                NotifyEventInternal("PlayerChangedStage", 1);
            }
        }

        private void Update()
        {
            if (!IsGameplayScene(SceneManager.GetActiveScene().name)) return;

            // Ensure WorldMapManager subscription if it initialized after us
            if (_isActive && WorldMapManager.Instance != null && !_hasRecordedInitialStage && WorldMapManager.Instance.IsWorldInitialized)
            {
                SubscribeWorldEvents();
            }

            // Track local player movement distance for tut_01_move_aim
            if (_isActive && CurrentStep != null &&
                string.Equals(CurrentStep.completionEvent, "PlayerMovedDistance", StringComparison.OrdinalIgnoreCase))
            {
                PlayerController local = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
                if (local != null && !local.IsRemotePlayer)
                {
                    Vector3 pos = local.transform.position;
                    if (_hasLastPlayerPos)
                    {
                        Vector2 delta = new Vector2(pos.x - _lastLocalPlayerPos.x, pos.z - _lastLocalPlayerPos.z);
                        float dist = delta.magnitude;
                        // Ignore large teleports (> 4m in a single frame)
                        if (dist > 0.001f && dist < 4.0f)
                        {
                            int prevInt = Mathf.FloorToInt(_currentStepProgress);
                            _currentStepProgress += dist;
                            int nextInt = Mathf.FloorToInt(_currentStepProgress);
                            if (_currentStepProgress >= Mathf.Max(1, CurrentStep.targetCount))
                            {
                                CompleteCurrentRequiredStep();
                            }
                            else if (nextInt != prevInt)
                            {
                                OnTutorialStateChanged?.Invoke();
                            }
                        }
                    }
                    _lastLocalPlayerPos = pos;
                    _hasLastPlayerPos = true;
                }
            }

            // Auto-dismiss optional acknowledge tips after 12 seconds
            if (_activeOptionalStep != null && _optionalAutoDismissTimer > 0f)
            {
                _optionalAutoDismissTimer -= Time.unscaledDeltaTime;
                if (_optionalAutoDismissTimer <= 0f)
                {
                    AcknowledgeActiveOptionalStep();
                }
            }

            // Poll contextual optional triggers every 0.35s (zero per-frame overhead)
            _contextPollTimer -= Time.unscaledDeltaTime;
            if (_contextPollTimer <= 0f)
            {
                _contextPollTimer = 0.35f;
                PollContextualOptionalSteps();
            }
        }

        private void PollContextualOptionalSteps()
        {
            if (_activeOptionalStep != null || _optionalSteps.Count == 0) return;

            PlayerController local = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (local == null || local.IsRemotePlayer) return;

            for (int i = 0; i < _optionalSteps.Count; i++)
            {
                TutorialStepData step = _optionalSteps[i];
                if (step == null || _completedStepIds.Contains(step.id)) continue;
                if (step.coopOnly && !EmpireNetworkManager.IsMultiplayer) continue;

                if (string.Equals(step.triggerCondition, "OnNearEnterableBuilding", StringComparison.OrdinalIgnoreCase))
                {
                    if (IsLocalPlayerNearUnlockedDoor(local.transform.position, 4.8f))
                    {
                        ActivateOptionalStep(step, autoDismissSeconds: -1f);
                        return;
                    }
                }
                else if (string.Equals(step.triggerCondition, "OnWeatherOrNightStarted", StringComparison.OrdinalIgnoreCase))
                {
                    bool hasWeather = WeatherManager.Instance != null && WeatherManager.Instance.CurrentWeather != WeatherType.Clear;
                    bool isNight = DayNightManager.Instance != null && DayNightManager.Instance.IsNight;
                    if (hasWeather || isNight)
                    {
                        ActivateOptionalStep(step, autoDismissSeconds: 12f);
                        return;
                    }
                }
            }
        }

        private void TryTriggerCoopTipIfNeeded()
        {
            if (!EmpireNetworkManager.IsMultiplayer) return;
            if (_activeOptionalStep != null) return;

            for (int i = 0; i < _optionalSteps.Count; i++)
            {
                TutorialStepData step = _optionalSteps[i];
                if (step == null || !step.coopOnly || _completedStepIds.Contains(step.id)) continue;
                if (string.Equals(step.triggerCondition, "OnCoopMatchStarted", StringComparison.OrdinalIgnoreCase))
                {
                    TutorialHUD.GetOrCreate();
                    ActivateOptionalStep(step, autoDismissSeconds: 12f);
                    return;
                }
            }
        }

        private static bool IsLocalPlayerNearUnlockedDoor(Vector3 playerPos, float maxDist)
        {
            var doors = BuildingDoorWarpTrigger.ActiveTriggers;
            float maxSqr = maxDist * maxDist;
            for (int i = 0; i < doors.Count; i++)
            {
                BuildingDoorWarpTrigger d = doors[i];
                if (d == null || !d.isActiveAndEnabled) continue;
                Vector3 diff = d.transform.position - playerPos;
                diff.y = 0f;
                if (diff.sqrMagnitude <= maxSqr)
                {
                    return true;
                }
            }
            return false;
        }

        private void ActivateOptionalStep(TutorialStepData step, float autoDismissSeconds)
        {
            if (step == null) return;
            _activeOptionalStep = step;
            _optionalAutoDismissTimer = autoDismissSeconds;
            TutorialHUD.GetOrCreate();
            OnTutorialStateChanged?.Invoke();
        }

        public void AcknowledgeActiveOptionalStep()
        {
            if (_activeOptionalStep == null) return;
            MarkStepCompleted(_activeOptionalStep.id);
            _activeOptionalStep = null;
            _optionalAutoDismissTimer = -1f;
            OnTutorialStateChanged?.Invoke();
        }

        // =========================================================================
        //  Static Event Notification API (Zero Coupling)
        // =========================================================================

        public static void NotifyEvent(string eventName, int amount = 1)
        {
            if (string.IsNullOrEmpty(eventName) || Instance == null) return;
            Instance.NotifyEventInternal(eventName, amount);
        }

        private void NotifyEventInternal(string eventName, int amount)
        {
            if (string.IsNullOrEmpty(eventName)) return;

            // Track retroactive actions so out-of-order players never get soft-locked
            if (IsRetroactiveAllowedEvent(eventName))
            {
                _performedRetroactiveEvents.Add(eventName);
            }

            // Track fire + reload components for tut_04_weapons_combat
            if (string.Equals(eventName, "PlayerFiredWeapon", StringComparison.OrdinalIgnoreCase))
            {
                _hasFiredWeapon = true;
            }
            else if (string.Equals(eventName, "PlayerReloadedWeapon", StringComparison.OrdinalIgnoreCase))
            {
                _hasReloadedWeapon = true;
            }
            else if (string.Equals(eventName, "PlayerMeleeAttacked", StringComparison.OrdinalIgnoreCase))
            {
                _meleeSwingCount += Mathf.Max(1, amount);
            }

            // Check optional step completion (e.g. PlayerEnteredInterior)
            if (_activeOptionalStep != null &&
                string.Equals(_activeOptionalStep.completionEvent, eventName, StringComparison.OrdinalIgnoreCase))
            {
                AcknowledgeActiveOptionalStep();
            }

            if (!_isActive || CurrentStep == null) return;

            // Special composite check for tut_04_weapons_combat
            if (string.Equals(CurrentStep.completionEvent, "PlayerFiredAndReloaded", StringComparison.OrdinalIgnoreCase))
            {
                OnTutorialStateChanged?.Invoke();
                if ((_hasFiredWeapon && _hasReloadedWeapon) || _meleeSwingCount >= 2 ||
                    string.Equals(eventName, "PlayerFiredAndReloaded", StringComparison.OrdinalIgnoreCase))
                {
                    CompleteCurrentRequiredStep();
                }
                return;
            }

            if (string.Equals(CurrentStep.completionEvent, eventName, StringComparison.OrdinalIgnoreCase))
            {
                _currentStepProgress += Mathf.Max(1, amount);
                OnTutorialStateChanged?.Invoke();
                if (_currentStepProgress >= Mathf.Max(1, CurrentStep.targetCount))
                {
                    CompleteCurrentRequiredStep();
                }
            }
        }

        private static bool IsRetroactiveAllowedEvent(string eventName)
        {
            return string.Equals(eventName, "PlayerOpenedInventory", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(eventName, "PlayerOpenedCrafting", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(eventName, "PlayerOpenedWeaponUpgrade", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(eventName, "PlayerChangedStage", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(eventName, "PlayerEnteredInterior", StringComparison.OrdinalIgnoreCase);
        }

        private void CompleteCurrentRequiredStep()
        {
            TutorialStepData finished = CurrentStep;
            if (finished != null)
            {
                MarkStepCompleted(finished.id);
            }
            AdvanceToNextIncompleteRequiredStep();
        }

        private void AdvanceToNextIncompleteRequiredStep()
        {
            _currentStepProgress = 0f;
            _hasLastPlayerPos = false;

            while (true)
            {
                _currentRequiredIndex++;
                if (_currentRequiredIndex >= _requiredSteps.Count)
                {
                    FinishAllRequiredTutorialSteps();
                    return;
                }

                TutorialStepData next = _requiredSteps[_currentRequiredIndex];
                if (next == null) continue;

                if (_completedStepIds.Contains(next.id))
                {
                    continue;
                }

                // Auto-complete if player already performed this menu/travel action out-of-order
                if (_performedRetroactiveEvents.Contains(next.completionEvent))
                {
                    MarkStepCompleted(next.id);
                    continue;
                }

                // Also auto-complete tut_04 if player already fired & reloaded earlier in this session
                if (string.Equals(next.completionEvent, "PlayerFiredAndReloaded", StringComparison.OrdinalIgnoreCase) &&
                    ((_hasFiredWeapon && _hasReloadedWeapon) || _meleeSwingCount >= 2))
                {
                    MarkStepCompleted(next.id);
                    continue;
                }

                break;
            }

            OnTutorialStateChanged?.Invoke();
        }

        private void FinishAllRequiredTutorialSteps()
        {
            _isActive = false;
            _isTutorialSandboxSession = false;
            GameModeManager.SetMode(GameMode.Survival);
            PlayerPrefs.SetInt(PrefCompleted, 1);
            PlayerPrefs.Save();
            RefreshWorldPortalsAfterSandboxEnd();
            OnTutorialStateChanged?.Invoke();

            NotificationHUD.ShowInfo(
                "TUTORIAL COMPLETE",
                "ALL TRAINING STEPS COMPLETED!\nTHE FULL WORLD MAP IS NOW UNLOCKED. GOOD LUCK, OPERATIVE.",
                okLabel: "OK");
        }

        private static void RefreshWorldPortalsAfterSandboxEnd()
        {
            if (WorldMapManager.Instance == null || !WorldMapManager.Instance.IsWorldInitialized) return;
            int curX = WorldMapManager.Instance.CurrentPlayerX;
            int curY = WorldMapManager.Instance.CurrentPlayerY;
            TransitionPortal[] portals = FindObjectsByType<TransitionPortal>(FindObjectsSortMode.None);
            for (int i = 0; i < portals.Length; i++)
            {
                if (TransitionPortal.IsWorldPortal(portals[i]))
                {
                    portals[i].UpdatePortalVisibility(curX, curY);
                }
            }
        }

        private void MarkStepCompleted(string stepId)
        {
            if (string.IsNullOrEmpty(stepId)) return;
            _completedStepIds.Add(stepId);
            PlayerPrefs.SetInt(PrefStepPrefix + stepId, 1);
            PlayerPrefs.Save();
        }

        // =========================================================================
        //  Skip & Reset API (PlayerPrefs Persistence)
        // =========================================================================

        public static void MarkSkipped()
        {
            PendingAutoStartTutorial = false;
            PendingReplayReset = false;
            GameModeManager.SetMode(GameMode.Survival);
            PlayerPrefs.SetInt(PrefSkipped, 1);
            PlayerPrefs.Save();

            if (Instance != null)
            {
                Instance._isActive = false;
                Instance._isTutorialSandboxSession = false;
                Instance._activeOptionalStep = null;
                Instance._optionalAutoDismissTimer = -1f;
                RefreshWorldPortalsAfterSandboxEnd();
                Instance.OnTutorialStateChanged?.Invoke();
            }

            if (TutorialHUD.Instance != null)
            {
                TutorialHUD.Instance.HideAll();
            }
        }

        public static void ResetTutorialProgress()
        {
            PlayerPrefs.DeleteKey(PrefCompleted);
            PlayerPrefs.DeleteKey(PrefSkipped);

            TextAsset jsonAsset = Resources.Load<TextAsset>(JsonResourcePath);
            if (jsonAsset != null && !string.IsNullOrWhiteSpace(jsonAsset.text))
            {
                TutorialConfig cfg = JsonUtility.FromJson<TutorialConfig>(jsonAsset.text);
                if (cfg != null && cfg.steps != null)
                {
                    for (int i = 0; i < cfg.steps.Length; i++)
                    {
                        if (cfg.steps[i] != null && !string.IsNullOrEmpty(cfg.steps[i].id))
                        {
                            PlayerPrefs.DeleteKey(PrefStepPrefix + cfg.steps[i].id);
                        }
                    }
                }
            }

            PlayerPrefs.Save();

            if (Instance != null)
            {
                Instance._completedStepIds.Clear();
                Instance._performedRetroactiveEvents.Clear();
                Instance._hasFiredWeapon = false;
                Instance._hasReloadedWeapon = false;
                Instance._meleeSwingCount = 0;
                if (IsGameplayScene(SceneManager.GetActiveScene().name))
                {
                    Instance.StartTutorialSession();
                }
            }
        }
    }
}
