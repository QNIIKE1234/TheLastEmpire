using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TheLastEmpire
{
    /// <summary>
    /// Controls the dynamic night darkness fade and player personal light perimeter.
    /// Fades smoothly from a bright illuminated center to a moody dark environment over distance.
    /// Manages player screen coordinates and aspect ratio with zero GPU overhead.
    /// </summary>
    public class NightDarknessController : MonoBehaviour
    {
        public static NightDarknessController Instance { get; private set; }

        private static readonly int PropPlayerScreenPos = Shader.PropertyToID("_GlobalPlayerScreenPos");
        private static readonly int PropAspect = Shader.PropertyToID("_GlobalAspect");
        private static readonly int PropHasTorchLight = Shader.PropertyToID("_GlobalHasTorchLight");
        private static readonly int PropCampfireScreenPos = Shader.PropertyToID("_GlobalCampfireScreenPos");
        private static readonly int PropCampfireCount = Shader.PropertyToID("_GlobalCampfireCount");
        private static readonly int PropCampfirePositions = Shader.PropertyToID("_GlobalCampfirePositions");
        private static readonly int PropFlashlightDir = Shader.PropertyToID("_GlobalFlashlightDir");

        private const int MaxSimultaneousCampfires = 12;
        private readonly Vector4[] _campfireShaderBuffer = new Vector4[MaxSimultaneousCampfires];
        private readonly float[] _campfireDistBuffer = new float[MaxSimultaneousCampfires];
        private int _activeLightZoneCount = 0;

        [Header("Light / Flashlight Settings")]
        [SerializeField] private bool hasTorchLight = true;
        [SerializeField] private bool autoLightAtNight = true;

        [Header("Gradual Distance Falloff & Environment Visibility")]
        [Tooltip("Center bright radius around player")]
        [Range(0.02f, 0.4f)] public float innerRadius = 0.05f;
        [Tooltip("Outer fade radius where darkness reaches max level")]
        [Range(0.10f, 1.2f)] public float outerRadius = 0.225f;
        [Tooltip("Max darkness opacity outside light (0.96 = 96% dark)")]
        [Range(0.3f, 0.99f)] public float maxDarkness = 0.96f;

        private PlayerController _cachedPlayer;
        private float _playerSearchTimer = 0f;
        private GameObject _overlayCanvasObj;
        private Material _darknessMaterial;
        private float _currentVisionMultiplier = 1.0f;
        private Vector2 _lastPlayerScreenPos = new Vector2(0.5f, 0.5f);
        private float _lastScreenAspect = 16f / 9f;
        private float _currentOuterRadius = 0.45f;

        public float VisionBonusMultiplier { get; set; } = 1.0f;
        public bool HasTorchLight => hasTorchLight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("[NightDarknessController]");
                DontDestroyOnLoad(go);
                go.AddComponent<NightDarknessController>();
            }
        }

        private void Awake()
        {
            disableDarknessOverlay = false;
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                InitializeDarknessCanvas();
                SceneManager.sceneLoaded += HandleSceneLoaded;
                if (!IsGameplaySceneActive())
                {
                    HideForNonGameplayScene();
                }
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
            }
        }

        private static bool IsGameplaySceneActive()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName)) return false;
            return sceneName.IndexOf("Gameplay", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _cachedPlayer = null;
            InteriorOverrideActive = false;
            if (!IsGameplaySceneActive())
            {
                HideForNonGameplayScene();
            }
        }

        private void HideForNonGameplayScene()
        {
            if (_overlayCanvasObj != null && _overlayCanvasObj.activeSelf)
            {
                _overlayCanvasObj.SetActive(false);
            }
            Shader.SetGlobalVector(PropCampfireScreenPos, Vector4.zero);
            Shader.SetGlobalFloat(PropCampfireCount, 0f);
            for (int i = 0; i < MaxSimultaneousCampfires; i++) _campfireShaderBuffer[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(PropCampfirePositions, _campfireShaderBuffer);
            Shader.SetGlobalFloat("_GlobalDarknessAlpha", 0f);
            Shader.SetGlobalFloat("_GlobalNightDarkness", 0f);
            Shader.SetGlobalFloat("_GlobalNvgStrength", 0f);
            Shader.SetGlobalFloat("_GlobalRedFlareStrength", 0f);
            Shader.SetGlobalFloat("_GlobalFlashbangStrength", 0f);
            Shader.SetGlobalFloat("_GlobalSurvivorCampClean", 0f);
        }

        private void OnEnable()
        {
            disableDarknessOverlay = false;
        }

        private void Start()
        {
            disableDarknessOverlay = false;
        }

        private void InitializeDarknessCanvas()
        {
            Shader darknessShader = Shader.Find("Custom/NightDarknessOverlay");
            if (darknessShader == null)
            {
                Debug.LogWarning("[NightDarknessController] Shader 'Custom/NightDarknessOverlay' not found!");
                return;
            }

            _overlayCanvasObj = new GameObject("[NightDarknessOverlay]");
            DontDestroyOnLoad(_overlayCanvasObj);

            Canvas canvas = _overlayCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95; // In front of gameplay, behind pause menus

            UnityEngine.UI.CanvasScaler scaler = _overlayCanvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            // Create Fullscreen Image with the darkness shader
            GameObject imgObj = new GameObject("DarknessMask");
            imgObj.transform.SetParent(_overlayCanvasObj.transform, false);

            UnityEngine.UI.Image img = imgObj.AddComponent<UnityEngine.UI.Image>();
            _darknessMaterial = new Material(darknessShader);
            img.material = _darknessMaterial;
            img.color = Color.white;
            img.raycastTarget = false;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        [Header("Debug Controls")]
        [SerializeField] private bool disableDarknessOverlay = false;

        public bool InteriorOverrideActive { get; set; } = false;

        public bool DisableDarknessOverlay
        {
            get => disableDarknessOverlay;
            set
            {
                disableDarknessOverlay = value;
                if (_overlayCanvasObj != null)
                {
                    _overlayCanvasObj.SetActive(!disableDarknessOverlay && !InteriorOverrideActive);
                }
            }
        }

        private void Update()
        {
            if (!IsGameplaySceneActive())
            {
                HideForNonGameplayScene();
                return;
            }

            HandleInput();
            UpdatePlayerScreenPosition();

            // Keep Daytime, Building Interiors, and inhabited Survivor Camps 100% clean of 2D darkness fog overdraw
            // (Except when a Night Combat visual overlay like NVG, Red Sky Flare, or UV Flashbang is active!)
            bool isInhabitedCamp = RuinEnvironmentDresser.IsCurrentStageInhabitedSurvivorCamp();
            Shader.SetGlobalFloat("_GlobalSurvivorCampClean", isInhabitedCamp ? 1f : 0f);

            if (_overlayCanvasObj != null)
            {
                bool hasNightCombatOverlay = NightCombatItemManager.Instance != null &&
                                             NightCombatItemManager.Instance.HasScreenOverlayVisual;
                bool suppressDarknessFog = disableDarknessOverlay || InteriorOverrideActive || isInhabitedCamp;
                if (!suppressDarknessFog || (!disableDarknessOverlay && hasNightCombatOverlay))
                {
                    bool isNightOrDusk = (DayNightManager.Instance != null)
                        ? (DayNightManager.Instance.IsNight || DayNightManager.Instance.CurrentDarknessAlpha > 0.005f)
                        : true;
                    bool shouldBeActive = (!suppressDarknessFog && isNightOrDusk) || hasNightCombatOverlay;
                    if (_overlayCanvasObj.activeSelf != shouldBeActive)
                    {
                        _overlayCanvasObj.SetActive(shouldBeActive);
                    }
                }
                else
                {
                    if (_overlayCanvasObj.activeSelf) _overlayCanvasObj.SetActive(false);
                }
            }

            // รวบรวมแหล่งกำเนิดแสงที่เปิดอยู่พร้อมกันสูงสุด 12 จุด (Zero GC):
            // - Campfire: วงสว่างเต็ม (0.62)
            // - Wooden Lantern Post / Sanity Beacon / Toggleable Lamps: วงสว่าง 50% ของแคมป์ไฟ (0.31)
            float targetVisionBonus = 1.0f;
            int activeCampfireCount = 0;
            Camera mainCam = Camera.main;

            if (_cachedPlayer != null && mainCam != null)
            {
                Vector3 pPos = _cachedPlayer.transform.position;

                // 1. Campfires (100% radius)
                for (int i = 0; i < CampfireBuilding.ActiveCampfires.Count; i++)
                {
                    CampfireBuilding cb = CampfireBuilding.ActiveCampfires[i];
                    if (cb == null || !cb.gameObject.activeInHierarchy) continue;

                    float d = Vector3.Distance(pPos, cb.transform.position);
                    if (d <= cb.VisionAuraRadius)
                    {
                        targetVisionBonus = Mathf.Max(targetVisionBonus, 1.0f + cb.NightVisionBonus);
                    }
                    TryInsertLightZone(mainCam, cb.transform.position + Vector3.up * 0.4f, d, cb.LightHoleRadius, ref activeCampfireCount);
                }

                // 2. Wooden Lantern Posts (50% of Campfire radius)
                for (int i = 0; i < WoodenLanternPostBuilding.ActiveLanterns.Count; i++)
                {
                    WoodenLanternPostBuilding lp = WoodenLanternPostBuilding.ActiveLanterns[i];
                    if (lp == null || !lp.IsLit) continue;

                    float d = Vector3.Distance(pPos, lp.transform.position);
                    TryInsertLightZone(mainCam, lp.transform.position + Vector3.up * 1.4f, d, lp.LightHoleRadius, ref activeCampfireCount);
                }

                // 3. Sanity Beacon Lanterns (50% of Campfire radius when powered)
                for (int i = 0; i < SanityBeaconBuilding.ActiveBeacons.Count; i++)
                {
                    SanityBeaconBuilding sb = SanityBeaconBuilding.ActiveBeacons[i];
                    if (sb == null || !sb.IsLit) continue;

                    float d = Vector3.Distance(pPos, sb.transform.position);
                    TryInsertLightZone(mainCam, sb.transform.position + Vector3.up * 0.9f, d, sb.LightHoleRadius, ref activeCampfireCount);
                }

                // 4. Toggleable Lamps & Stoves (Desk Lamp, Floor Lamp, Wood Stove, etc. — 50% of Campfire radius when ON)
                for (int i = 0; i < ToggleableLampFurniture.ActiveLamps.Count; i++)
                {
                    ToggleableLampFurniture lamp = ToggleableLampFurniture.ActiveLamps[i];
                    if (lamp == null || !lamp.IsLit) continue;

                    float d = Vector3.Distance(pPos, lamp.transform.position);
                    TryInsertLightZone(mainCam, lamp.transform.position + Vector3.up * 0.9f, d, lamp.LightHoleRadius, ref activeCampfireCount);
                }
            }

            for (int i = activeCampfireCount; i < MaxSimultaneousCampfires; i++)
            {
                _campfireShaderBuffer[i] = Vector4.zero;
            }

            VisionBonusMultiplier = targetVisionBonus;
            _currentVisionMultiplier = Mathf.MoveTowards(_currentVisionMultiplier, VisionBonusMultiplier, Time.deltaTime * 1.5f);

            float currentInner = innerRadius * _currentVisionMultiplier;
            float currentOuter = outerRadius * _currentVisionMultiplier;
            float currentMaxDarkness = maxDarkness;
            _currentOuterRadius = currentOuter;
            _activeLightZoneCount = activeCampfireCount;

            Shader.SetGlobalFloat(PropCampfireCount, activeCampfireCount);
            Shader.SetGlobalVectorArray(PropCampfirePositions, _campfireShaderBuffer);
            Shader.SetGlobalVector(PropCampfireScreenPos, activeCampfireCount > 0 ? _campfireShaderBuffer[0] : Vector4.zero);

            if (_darknessMaterial != null)
            {
                _darknessMaterial.SetFloat("_InnerRadius", currentInner);
                _darknessMaterial.SetFloat("_OuterRadius", currentOuter);
                _darknessMaterial.SetFloat("_MaxDarkness", currentMaxDarkness);
            }
        }

        private void TryInsertLightZone(Camera cam, Vector3 worldPos, float dist, float lightHoleRadius, ref int count)
        {
            if (dist >= 42f || lightHoleRadius <= 0.01f) return;

            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            if (vp.z <= 0f || vp.x < -1.2f || vp.x > 2.2f || vp.y < -1.2f || vp.y > 2.2f) return;

            Vector4 packed = new Vector4(vp.x, vp.y, lightHoleRadius, 1f);

            if (count < MaxSimultaneousCampfires)
            {
                int insertIdx = count;
                while (insertIdx > 0 && dist < _campfireDistBuffer[insertIdx - 1])
                {
                    _campfireDistBuffer[insertIdx] = _campfireDistBuffer[insertIdx - 1];
                    _campfireShaderBuffer[insertIdx] = _campfireShaderBuffer[insertIdx - 1];
                    insertIdx--;
                }
                _campfireDistBuffer[insertIdx] = dist;
                _campfireShaderBuffer[insertIdx] = packed;
                count++;
            }
            else if (dist < _campfireDistBuffer[MaxSimultaneousCampfires - 1])
            {
                int insertIdx = MaxSimultaneousCampfires - 1;
                while (insertIdx > 0 && dist < _campfireDistBuffer[insertIdx - 1])
                {
                    _campfireDistBuffer[insertIdx] = _campfireDistBuffer[insertIdx - 1];
                    _campfireShaderBuffer[insertIdx] = _campfireShaderBuffer[insertIdx - 1];
                    insertIdx--;
                }
                _campfireDistBuffer[insertIdx] = dist;
                _campfireShaderBuffer[insertIdx] = packed;
            }
        }

        private void HandleInput()
        {
            if (Keyboard.current == null || HUDNavigationManager.IsTypingInInputField()) return;

            // L key (or F key) toggles torch / flashlight
            if (Keyboard.current.lKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame)
            {
                ToggleTorchLight();
            }
        }

        public void ToggleTorchLight()
        {
            hasTorchLight = !hasTorchLight;
            Debug.Log($"[NightDarknessController] Light: {(hasTorchLight ? "ON" : "OFF")}");
        }

        public void SetTorchLight(bool state)
        {
            hasTorchLight = state;
        }

        private void UpdatePlayerScreenPosition()
        {
            // Always prefer LocalPlayer in Online Co-op so remote avatars never hijack the local darkness/campfire vision center!
            if (_cachedPlayer == null || _cachedPlayer.IsRemotePlayer)
            {
                _cachedPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
                if (_cachedPlayer == null || _cachedPlayer.IsRemotePlayer)
                {
                    _cachedPlayer = null;
                    _playerSearchTimer -= Time.deltaTime;
                    if (_playerSearchTimer <= 0f)
                    {
                        _playerSearchTimer = 1.0f;
                        PlayerController[] players = Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                        for (int i = 0; i < players.Length; i++)
                        {
                            if (players[i] != null && !players[i].IsRemotePlayer)
                            {
                                _cachedPlayer = players[i];
                                break;
                            }
                        }
                    }
                }
            }

            Vector2 screenPos = new Vector2(0.5f, 0.5f); // Center fallback
            Camera mainCam = Camera.main;

            if (_cachedPlayer != null && mainCam != null)
            {
                Vector3 vp = mainCam.WorldToViewportPoint(_cachedPlayer.transform.position);
                screenPos = new Vector2(vp.x, vp.y);
            }

            _lastPlayerScreenPos = screenPos;

            // Push Viewport Position of player & Screen Aspect
            Shader.SetGlobalVector(PropPlayerScreenPos, new Vector4(screenPos.x, screenPos.y, 0f, 0f));

            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            _lastScreenAspect = aspect;
            Shader.SetGlobalFloat(PropAspect, aspect);

            // Automatically turn on torch when entering night
            if (autoLightAtNight && DayNightManager.Instance != null && DayNightManager.Instance.IsNight && !hasTorchLight)
            {
                hasTorchLight = true;
            }

            Shader.SetGlobalFloat(PropHasTorchLight, hasTorchLight ? 1.0f : 0.0f);
        }

        /// <summary>
        /// Returns true if a world position is currently inside the local player's night vision
        /// (daytime, interior, personal light perimeter, campfire aura, tactical flashlight cone,
        /// or full-stage Night Combat items like NVG, Signal Flare, Thermal Bio-Visor, UV Flashbang).
        /// Used to hide overhead enemy names and HP bars outside vision at night while keeping models intact.
        /// </summary>
        public bool IsWorldPositionVisibleAtNight(Vector3 worldPos)
        {
            if (disableDarknessOverlay || InteriorOverrideActive) return true;

            if (DayNightManager.Instance == null ||
                (!DayNightManager.Instance.IsNight && DayNightManager.Instance.CurrentDarknessAlpha <= 0.15f))
            {
                return true;
            }

            // Full-stage Night Combat items reveal enemies everywhere on screen
            NightCombatItemManager ncm = NightCombatItemManager.Instance;
            if (ncm != null && (ncm.IsNvgActive || ncm.IsRedFlareActive || ncm.IsThermalVisorActive || ncm.FlashbangTimer > 0f))
            {
                return true;
            }

            Camera mainCam = Camera.main;
            if (mainCam == null) return true;

            Vector3 vp = mainCam.WorldToViewportPoint(worldPos + Vector3.up * 0.5f);
            if (vp.z <= 0f) return false;

            float aspect = _lastScreenAspect > 0.1f ? _lastScreenAspect : ((float)Screen.width / Mathf.Max(1, Screen.height));
            Vector2 diff = new Vector2((vp.x - _lastPlayerScreenPos.x) * aspect, vp.y - _lastPlayerScreenPos.y);
            float dist = diff.magnitude;

            // 1. Personal torch / night vision perimeter around local player
            if (hasTorchLight && dist <= _currentOuterRadius * 0.88f)
            {
                return true;
            }

            // 2. Tactical Flashlight directional beam cone + close halo
            Vector4 fl = Shader.GetGlobalVector(PropFlashlightDir);
            if (fl.w > 0.05f)
            {
                if (dist <= 0.22f) return true;
                if (dist > 0.001f)
                {
                    Vector2 aimDir = new Vector2(fl.x, fl.y);
                    if (aimDir.sqrMagnitude > 0.0001f)
                    {
                        aimDir.Normalize();
                        float coneReach = Mathf.Max(0.35f, fl.z);
                        float cosAng = Vector2.Dot(diff / dist, aimDir);
                        if (cosAng >= 0.78f && dist <= coneReach * 0.92f)
                        {
                            return true;
                        }
                    }
                }
            }

            // 3. Campfire, Lantern Post, Sanity Beacon & Toggleable Lamp dynamic light zones (up to 12 simultaneous)
            int zoneCount = Mathf.Min(_activeLightZoneCount, MaxSimultaneousCampfires);
            for (int i = 0; i < zoneCount; i++)
            {
                Vector4 zone = _campfireShaderBuffer[i];
                if (zone.w < 0.5f) continue;
                Vector2 cDiff = new Vector2((vp.x - zone.x) * aspect, vp.y - zone.y);
                if (cDiff.magnitude <= zone.z * 0.92f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
