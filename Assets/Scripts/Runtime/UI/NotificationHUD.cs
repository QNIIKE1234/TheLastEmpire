using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastEmpire
{
    public enum NotificationMode
    {
        Hidden = 0,
        Loading = 1,
        Info = 2,
        Confirm = 3
    }

    /// <summary>
    /// NotificationHUD — Unified modal notification, confirmation, and asset-loading HUD.
    /// Automatically binds to the authored Notification_HUD prefab hierarchy:
    ///   Notification_HUD / Panel / TitlePanel (Titile_text) + Description (Des_Text (TMP)) + ButtonBar (Yes_Button, No_Button).
    /// Supports Loading (no buttons, live progress), Info (single OK button), and Confirm (YES/NO buttons) across all scenes.
    /// </summary>
    public class NotificationHUD : MonoBehaviour
    {
        public static NotificationHUD Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        private const string AddressablePrefabKey = "Prefabs/UI/Notification_HUD";
        private static bool _sceneHookRegistered = false;
        private static GameObject _cachedTemplateClone = null;

        private struct QueuedNotification
        {
            public NotificationMode mode;
            public string title;
            public string description;
            public string yesLabel;
            public string noLabel;
            public Action onYes;
            public Action onNo;
            public float autoHideSeconds;
        }

        [Header("Notification HUD References (Auto-Wired)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private GameObject descriptionPanel;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private GameObject buttonBar;
        [SerializeField] private Button yesButton;
        [SerializeField] private TMP_Text yesButtonText;
        [SerializeField] private Button noButton;
        [SerializeField] private TMP_Text noButtonText;

        [Header("Behavior")]
        [SerializeField] private bool hideOnAwake = true;
        [SerializeField] private float fadeInDuration = 0.14f;

        private CanvasGroup _canvasGroup;
        private NotificationMode _currentMode = NotificationMode.Hidden;
        private Action _onYesCallback;
        private Action _onNoCallback;
        private float _autoHideRemaining = -1f;
        private float _fadeElapsed = 0f;
        private bool _isFadingIn = false;
        private bool _isVisible = false;
        private readonly Queue<QueuedNotification> _queue = new Queue<QueuedNotification>();

        public NotificationMode CurrentMode => _currentMode;
        public bool IsShowing => _isVisible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (!_sceneHookRegistered)
            {
                _sceneHookRegistered = true;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            BindExistingSceneModalHud();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindExistingSceneModalHud();
        }

        /// <summary>
        /// Discovers an authored modal Notification_HUD placed in the active scene (e.g. MainMenu)
        /// without clashing with Gameplay_3D's legacy toast banner (NamePanel/NotificationPanel).
        /// </summary>
        private static NotificationHUD BindExistingSceneModalHud()
        {
            if (Instance != null)
            {
                return Instance;
            }

            // 1. Existing component (even if inactive, ignoring our hidden template clone)
            NotificationHUD[] existingList = FindObjectsByType<NotificationHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < existingList.Length; i++)
            {
                NotificationHUD existing = existingList[i];
                if (existing == null || existing.gameObject == _cachedTemplateClone) continue;
                Instance = existing;
                existing.AutoWireReferences();
                CaptureTemplateIfNeeded(existing.gameObject);
                return existing;
            }

            // 2. Authored prefab instance in scene that hasn't had NotificationHUD attached yet
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int c = 0; c < canvases.Length; c++)
            {
                Canvas canvas = canvases[c];
                if (canvas == null) continue;

                Transform[] all = canvas.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null) continue;
                    if (IsModalNotificationRoot(t))
                    {
                        NotificationHUD attached = t.GetComponent<NotificationHUD>();
                        if (attached == null)
                        {
                            attached = t.gameObject.AddComponent<NotificationHUD>();
                        }
                        Instance = attached;
                        attached.AutoWireReferences();
                        CaptureTemplateIfNeeded(t.gameObject);
                        return attached;
                    }
                }
            }

            return null;
        }

        private static bool IsModalNotificationRoot(Transform candidate)
        {
            if (candidate == null) return false;
            if (!candidate.name.Equals("Notification_HUD", System.StringComparison.OrdinalIgnoreCase) &&
                !candidate.name.StartsWith("Notification_HUD", System.StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Distinguish the new modal Notification_HUD (Panel/TitlePanel + Description + ButtonBar)
            // from Gameplay_3D's legacy event banner (NamePanel/NotificationPanel).
            bool hasTitlePanel = candidate.Find("Panel/TitlePanel") != null || candidate.Find("TitlePanel") != null;
            bool hasButtonBar = candidate.Find("Panel/ButtonBar") != null || candidate.Find("ButtonBar") != null;
            bool hasDescription = candidate.Find("Panel/Description") != null || candidate.Find("Description") != null;
            return hasTitlePanel && (hasButtonBar || hasDescription);
        }

        private static void CaptureTemplateIfNeeded(GameObject sourceObj)
        {
            if (_cachedTemplateClone != null || sourceObj == null) return;

            bool wasActive = sourceObj.activeSelf;
            sourceObj.SetActive(false);
            GameObject clone = Instantiate(sourceObj);
            sourceObj.SetActive(wasActive);

            clone.name = "[Notification_HUD_Template]";
            clone.SetActive(false);

            // Strip any live NotificationHUD instance on the hidden template so FindFirstObjectByType never picks it
            NotificationHUD templateComp = clone.GetComponent<NotificationHUD>();
            if (templateComp != null)
            {
                Destroy(templateComp);
            }

            DontDestroyOnLoad(clone);
            _cachedTemplateClone = clone;
        }

        /// <summary>
        /// Ensures a NotificationHUD instance is available in the current scene.
        /// Uses the scene's Notification_HUD if present, otherwise instantiates from Addressables or the cached prefab clone.
        /// </summary>
        public static NotificationHUD GetOrCreate()
        {
            NotificationHUD hud = BindExistingSceneModalHud();
            if (hud != null) return hud;

            Canvas targetCanvas = FindBestOverlayCanvas();
            if (targetCanvas == null)
            {
                GameObject canvasGo = new GameObject("NotificationHUD_Canvas");
                targetCanvas = canvasGo.AddComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                targetCanvas.sortingOrder = 9500;
                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                canvasGo.AddComponent<GraphicRaycaster>();
            }

            GameObject prefab = AddressableManager.LoadAsset<GameObject>(AddressablePrefabKey)
                             ?? AddressableManager.LoadAsset<GameObject>("Notification_HUD")
                             ?? _cachedTemplateClone;

            if (prefab == null)
            {
                return null;
            }

            GameObject spawned = Instantiate(prefab, targetCanvas.transform, false);
            spawned.name = "Notification_HUD";
            spawned.transform.SetAsLastSibling();

            RectTransform rt = spawned.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
            }

            NotificationHUD comp = spawned.GetComponent<NotificationHUD>();
            if (comp == null)
            {
                comp = spawned.AddComponent<NotificationHUD>();
            }
            Instance = comp;
            comp.AutoWireReferences();
            return comp;
        }

        private static Canvas FindBestOverlayCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Canvas best = null;
            int bestScore = int.MinValue;

            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c == null || !c.isActiveAndEnabled) continue;
                if (c.renderMode == RenderMode.WorldSpace) continue;

                int score = c.sortingOrder;
                if (c.name.Equals("GameUI_Canvas", System.StringComparison.OrdinalIgnoreCase)) score += 1000;
                else if (c.name.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0) score += 800;
                else if (c.name.IndexOf("Canvas", System.StringComparison.OrdinalIgnoreCase) >= 0) score += 200;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Prefer the newly loaded scene's Notification_HUD if previous reference is destroyed/null
                if (Instance == null)
                {
                    Instance = this;
                }
            }
            else
            {
                Instance = this;
            }

            AutoWireReferences();
            CaptureTemplateIfNeeded(gameObject);

            if (hideOnAwake && !_isVisible)
            {
                SetVisualActive(false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!_isVisible) return;

            if (_isFadingIn && _canvasGroup != null)
            {
                _fadeElapsed += Time.unscaledDeltaTime;
                float t = fadeInDuration > 0.001f ? Mathf.Clamp01(_fadeElapsed / fadeInDuration) : 1f;
                _canvasGroup.alpha = t;
                if (t >= 1f)
                {
                    _isFadingIn = false;
                }
            }

            if (_autoHideRemaining > 0f)
            {
                _autoHideRemaining -= Time.unscaledDeltaTime;
                if (_autoHideRemaining <= 0f)
                {
                    _autoHideRemaining = -1f;
                    DismissInternal(invokeYes: true);
                    return;
                }
            }

            if (_currentMode == NotificationMode.Info || _currentMode == NotificationMode.Confirm)
            {
                bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool enterPressed = Keyboard.current != null &&
                                    (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame);

                if (escPressed)
                {
                    if (_currentMode == NotificationMode.Confirm)
                    {
                        DismissInternal(invokeYes: false);
                    }
                    else
                    {
                        DismissInternal(invokeYes: true);
                    }
                }
                else if (enterPressed)
                {
                    DismissInternal(invokeYes: true);
                }
            }
        }

        public void AutoWireReferences()
        {
            Transform root = transform;
            if (panelRoot == null)
            {
                Transform p = root.Find("Panel");
                panelRoot = p != null ? p.gameObject : gameObject;
            }

            Transform searchRoot = panelRoot != null ? panelRoot.transform : root;

            if (titlePanel == null)
            {
                Transform tp = searchRoot.Find("TitlePanel") ?? root.Find("TitlePanel");
                if (tp != null) titlePanel = tp.gameObject;
            }

            if (titleText == null && titlePanel != null)
            {
                // Prefab currently names the TMP child "Titile_text" — support both exact & fallback lookup
                Transform tt = titlePanel.transform.Find("Titile_text")
                            ?? titlePanel.transform.Find("Title_text")
                            ?? titlePanel.transform.Find("Title_Text")
                            ?? titlePanel.transform.Find("Text (TMP)");
                titleText = tt != null ? tt.GetComponent<TMP_Text>() : titlePanel.GetComponentInChildren<TMP_Text>(true);
            }

            if (descriptionPanel == null)
            {
                Transform dp = searchRoot.Find("Description") ?? root.Find("Description");
                if (dp != null) descriptionPanel = dp.gameObject;
            }

            if (descriptionText == null && descriptionPanel != null)
            {
                Transform dt = descriptionPanel.transform.Find("Des_Text (TMP)")
                            ?? descriptionPanel.transform.Find("Description_Text")
                            ?? descriptionPanel.transform.Find("Text (TMP)");
                descriptionText = dt != null ? dt.GetComponent<TMP_Text>() : descriptionPanel.GetComponentInChildren<TMP_Text>(true);
            }

            if (buttonBar == null)
            {
                Transform bb = searchRoot.Find("ButtonBar") ?? root.Find("ButtonBar");
                if (bb != null) buttonBar = bb.gameObject;
            }

            if (buttonBar != null)
            {
                if (yesButton == null)
                {
                    Transform yb = buttonBar.transform.Find("Yes_Button") ?? buttonBar.transform.Find("Confirm_Button");
                    if (yb != null) yesButton = yb.GetComponent<Button>();
                }
                if (noButton == null)
                {
                    Transform nb = buttonBar.transform.Find("No_Button") ?? buttonBar.transform.Find("Cancel_Button");
                    if (nb != null) noButton = nb.GetComponent<Button>();
                }
            }

            if (yesButton != null && yesButtonText == null)
            {
                yesButtonText = yesButton.GetComponentInChildren<TMP_Text>(true);
            }
            if (noButton != null && noButtonText == null)
            {
                noButtonText = noButton.GetComponentInChildren<TMP_Text>(true);
            }

            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (yesButton != null)
            {
                yesButton.onClick.RemoveListener(HandleYesClicked);
                yesButton.onClick.AddListener(HandleYesClicked);
            }
            if (noButton != null)
            {
                noButton.onClick.RemoveListener(HandleNoClicked);
                noButton.onClick.AddListener(HandleNoClicked);
            }
        }

        // =========================================================================
        //  Static Convenience API (Callable from Anywhere in the Project)
        // =========================================================================

        /// <summary>
        /// Displays a blocking loading modal (no buttons) using Notification_HUD.
        /// Ideal for Addressables asset preloading, matchmaking, or saving.
        /// </summary>
        public static bool ShowLoading(string title, string description)
        {
            NotificationHUD hud = GetOrCreate();
            if (hud == null) return false;
            hud.OpenLoading(title, description);
            return true;
        }

        /// <summary>
        /// Updates the active Loading modal's title & description text without re-triggering fade-in.
        /// </summary>
        public static bool UpdateLoading(string title, string description)
        {
            NotificationHUD hud = Instance ?? GetOrCreate();
            if (hud == null) return false;
            if (!hud.IsShowing || hud.CurrentMode != NotificationMode.Loading)
            {
                hud.OpenLoading(title, description);
                return true;
            }
            hud.ApplyTexts(title, description);
            return true;
        }

        /// <summary>
        /// Updates the active Loading modal with a normalized progress value (0..1).
        /// </summary>
        public static bool UpdateLoadingProgress(float progress01, string title = "LOADING ASSETS", string detail = null)
        {
            int pct = Mathf.Clamp(Mathf.RoundToInt(progress01 * 100f), 0, 100);
            string body = string.IsNullOrWhiteSpace(detail)
                ? $"LOADING GAME ASSETS...\n{pct}%"
                : $"{detail}\n{pct}%";
            return UpdateLoading(title, body);
        }

        /// <summary>
        /// Displays a single-button notification modal (OK).
        /// </summary>
        public static bool ShowInfo(
            string title,
            string description,
            Action onOk = null,
            string okLabel = "OK",
            float autoHideSeconds = -1f)
        {
            NotificationHUD hud = GetOrCreate();
            if (hud == null) return false;
            hud.OpenOrQueue(new QueuedNotification
            {
                mode = NotificationMode.Info,
                title = title,
                description = description,
                yesLabel = string.IsNullOrWhiteSpace(okLabel) ? "OK" : okLabel,
                noLabel = string.Empty,
                onYes = onOk,
                onNo = null,
                autoHideSeconds = autoHideSeconds
            });
            return true;
        }

        /// <summary>
        /// Displays a two-button confirmation modal (YES / NO).
        /// </summary>
        public static bool ShowConfirm(
            string title,
            string description,
            Action onYes,
            Action onNo = null,
            string yesLabel = "YES",
            string noLabel = "NO")
        {
            NotificationHUD hud = GetOrCreate();
            if (hud == null) return false;
            hud.OpenOrQueue(new QueuedNotification
            {
                mode = NotificationMode.Confirm,
                title = title,
                description = description,
                yesLabel = string.IsNullOrWhiteSpace(yesLabel) ? "YES" : yesLabel,
                noLabel = string.IsNullOrWhiteSpace(noLabel) ? "NO" : noLabel,
                onYes = onYes,
                onNo = onNo,
                autoHideSeconds = -1f
            });
            return true;
        }

        /// <summary>
        /// Hides the active Notification_HUD immediately (and clears queued items if clearQueue is true).
        /// </summary>
        public static void Hide(bool clearQueue = false)
        {
            if (Instance != null)
            {
                Instance.CloseModal(clearQueue);
            }
        }

        // =========================================================================
        //  Instance Implementation
        // =========================================================================

        public void OpenLoading(string title, string description)
        {
            AutoWireReferences();
            _currentMode = NotificationMode.Loading;
            _onYesCallback = null;
            _onNoCallback = null;
            _autoHideRemaining = -1f;

            ApplyTexts(title, description);

            if (buttonBar != null) buttonBar.SetActive(false);
            if (yesButton != null) yesButton.gameObject.SetActive(false);
            if (noButton != null) noButton.gameObject.SetActive(false);

            ShowVisual(playFade: !_isVisible);
        }

        private void OpenOrQueue(QueuedNotification item)
        {
            if (_isVisible)
            {
                _queue.Enqueue(item);
                return;
            }
            DisplayNotification(item);
        }

        private void DisplayNotification(QueuedNotification item)
        {
            AutoWireReferences();
            _currentMode = item.mode;
            _onYesCallback = item.onYes;
            _onNoCallback = item.onNo;
            _autoHideRemaining = item.autoHideSeconds;

            ApplyTexts(item.title, item.description);

            bool showYes = item.mode == NotificationMode.Info || item.mode == NotificationMode.Confirm;
            bool showNo = item.mode == NotificationMode.Confirm;

            if (buttonBar != null) buttonBar.SetActive(showYes || showNo);

            if (yesButton != null)
            {
                yesButton.gameObject.SetActive(showYes);
                if (yesButtonText != null && !string.IsNullOrWhiteSpace(item.yesLabel))
                {
                    yesButtonText.text = item.yesLabel;
                }
            }

            if (noButton != null)
            {
                noButton.gameObject.SetActive(showNo);
                if (noButtonText != null && !string.IsNullOrWhiteSpace(item.noLabel))
                {
                    noButtonText.text = item.noLabel;
                }
            }

            ShowVisual(playFade: true);
        }

        private void ApplyTexts(string title, string description)
        {
            if (titlePanel != null)
            {
                titlePanel.SetActive(!string.IsNullOrWhiteSpace(title));
            }
            if (titleText != null)
            {
                titleText.text = title ?? string.Empty;
            }
            if (descriptionPanel != null)
            {
                descriptionPanel.SetActive(true);
            }
            if (descriptionText != null)
            {
                descriptionText.text = description ?? string.Empty;
            }
        }

        private void ShowVisual(bool playFade)
        {
            _isVisible = true;
            SetVisualActive(true);
            transform.SetAsLastSibling();

            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
                if (playFade && fadeInDuration > 0.001f)
                {
                    _canvasGroup.alpha = 0f;
                    _fadeElapsed = 0f;
                    _isFadingIn = true;
                }
                else
                {
                    _canvasGroup.alpha = 1f;
                    _isFadingIn = false;
                }
            }
        }

        public void CloseModal(bool clearQueue = false)
        {
            if (clearQueue)
            {
                _queue.Clear();
            }

            _onYesCallback = null;
            _onNoCallback = null;
            _autoHideRemaining = -1f;
            _currentMode = NotificationMode.Hidden;
            _isVisible = false;
            _isFadingIn = false;
            SetVisualActive(false);

            if (!clearQueue && _queue.Count > 0)
            {
                DisplayNotification(_queue.Dequeue());
            }
        }

        private void SetVisualActive(bool active)
        {
            if (gameObject.activeSelf != active)
            {
                gameObject.SetActive(active);
            }
            if (panelRoot != null && panelRoot != gameObject && panelRoot.activeSelf != active)
            {
                panelRoot.SetActive(active);
            }
        }

        private void HandleYesClicked()
        {
            if (!_isVisible || _currentMode == NotificationMode.Loading) return;
            DismissInternal(invokeYes: true);
        }

        private void HandleNoClicked()
        {
            if (!_isVisible || _currentMode == NotificationMode.Loading) return;
            DismissInternal(invokeYes: false);
        }

        private void DismissInternal(bool invokeYes)
        {
            Action callback = invokeYes ? _onYesCallback : _onNoCallback;
            _onYesCallback = null;
            _onNoCallback = null;
            _autoHideRemaining = -1f;
            _currentMode = NotificationMode.Hidden;
            _isVisible = false;
            _isFadingIn = false;
            SetVisualActive(false);

            callback?.Invoke();

            if (!_isVisible && _queue.Count > 0)
            {
                DisplayNotification(_queue.Dequeue());
            }
        }
    }
}
