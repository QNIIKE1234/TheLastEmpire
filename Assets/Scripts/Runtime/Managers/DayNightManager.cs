using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace TheLastEmpire
{
    public class DayNightManager : MonoBehaviour
    {
        public static DayNightManager Instance { get; private set; }

        public enum TimePhase
        {
            Day,
            Dusk,
            Night
        }

        [Header("Timing Settings (Day-Night Cycle)")]
        [Tooltip("ความยาว 1 วันเต็มในเกม (วินาทีจริง) = 360 วินาที (6 นาที)")]
        [SerializeField] private float fullDayDuration = 360f;

        public float FullDayDuration => fullDayDuration;
        [Tooltip("ช่วงกลางวัน 06:00 - 18:00 (12 ชม. ในเกม) = 180 วินาที")]
        [SerializeField] private float dayDuration = 180f;
        [Tooltip("ช่วงพลบค่ำ 18:00 - 21:00 (3 ชม. ในเกม) = 45 วินาที")]
        [SerializeField] private float duskDuration = 45f;
        [Tooltip("ช่วงกลางคืน 21:00 - 06:00 (9 ชม. ในเกม) = 135 วินาที")]
        [SerializeField] private float nightDuration = 135f;
        [Tooltip("Smooth fade duration into darkness/dusk (seconds)")]
        [SerializeField] private float fadeSpeed = 1.2f;

        [Header("Speed Multiplier (Debug / Fast-Forward)")]
        [SerializeField] private float cycleSpeedMultiplier = 1.0f;

        [Header("GTA Vice City Mood & Tone (1986 Miami Neon-Sunset)")]
        [Tooltip("Enforces authentic GTA Vice City pastel-tropical day, hot coral-magenta sunset, and electric neon-violet midnight lighting.")]
        [SerializeField] private bool enableViceCityMood = true;
        [Tooltip("Late-dusk hot flamingo-magenta sunset sun color (blends across Dusk phase)")]
        [SerializeField] private Color viceCityLateDuskSunColor = new Color(1.0f, 0.34f, 0.58f, 1f);

        [Header("Dawn (Sunrise) Atmospheric Lighting (Vice City Cotton-Candy Coral Sunrise)")]
        [Tooltip("Pastel coral-peach sunrise sunlight color")]
        [SerializeField] private Color dawnSunColor = new Color(1.0f, 0.68f, 0.58f, 1f);
        [SerializeField] private float dawnSunIntensity = 1.12f;
        [Tooltip("Soft pastel lavender-turquoise morning ambient fill")]
        [SerializeField] private Color dawnAmbientColor = new Color(0.48f, 0.42f, 0.58f, 1f);
        [Tooltip("Soft Vice City dawn sky background tint")]
        [SerializeField] private Color dawnCameraColor = new Color(0.24f, 0.16f, 0.32f, 1f);
        [Tooltip("Morning ground ambient tint (pastel peach-rose haze)")]
        [SerializeField] private Color dawnGroundTint = new Color(1.0f, 0.87f, 0.84f, 1f);
        [Tooltip("Sunrise sun angle as it breaks over the eastern horizon")]
        [SerializeField] private Vector3 dawnSunriseSunAngle = new Vector3(18f, -90f, 0f);

        [Header("Scene Sun / Directional Light Dimming")]
        [SerializeField] private Light sceneDirectionalLight;
        [SerializeField] private float daySunIntensity = 1.46f;
        [SerializeField] private float duskSunIntensity = 1.24f;
        [SerializeField] private float nightSunIntensity = 0.34f;
        [SerializeField] private Color daySunColor = new Color(1.0f, 0.94f, 0.80f);
        [SerializeField] private Color duskSunColor = new Color(1.0f, 0.48f, 0.34f);
        [SerializeField] private Color nightSunColor = new Color(0.28f, 0.58f, 1.0f);

        [Header("Ambient & Shadow Fill (Vice City Pastel Turquoise / Ultraviolet Shadows)")]
        [SerializeField] private Color dayAmbientColor = new Color(0.42f, 0.56f, 0.68f);
        [SerializeField] private Color duskAmbientColor = new Color(0.48f, 0.25f, 0.52f);
        [SerializeField] private Color nightAmbientColor = new Color(0.16f, 0.09f, 0.28f);

        [Header("Dynamic Celestial Sun & Moon Path")]
        [Tooltip("When enabled, the directional light smoothly sweeps across the sky matching time of day")]
        [SerializeField] private bool dynamicLightAngle = true;
        [SerializeField] private Vector3 dayMorningSunAngle = new Vector3(28f, -105f, 0f);
        [SerializeField] private Vector3 dayNoonSunAngle = new Vector3(38f, -135f, 0f);
        [SerializeField] private Vector3 dayAfternoonSunAngle = new Vector3(30f, -155f, 0f);
        [SerializeField] private Vector3 duskStartSunAngle = new Vector3(30f, -155f, 0f);
        [SerializeField] private Vector3 duskSunsetSunAngle = new Vector3(16f, -175f, 0f);
        [SerializeField] private Vector3 nightMoonriseAngle = new Vector3(25f, 35f, 0f);
        [SerializeField] private Vector3 nightMidnightAngle = new Vector3(55f, 60f, 0f);
        [SerializeField] private Vector3 nightDawnpinAngle = new Vector3(30f, 80f, 0f);

        [Header("Visual Feedback (Camera Background Tint)")]
        [Tooltip("When enabled, keeps the void beyond the edge of the world pure pitch black (#000000) instead of tinting indigo/blue.")]
        [SerializeField] private bool keepWorldEdgePureBlack = true;
        [SerializeField] private Color dayCameraColor = Color.black;
        [SerializeField] private Color duskCameraColor = Color.black;
        [SerializeField] private Color nightCameraColor = Color.black;

        [Header("Ground Plane Ambient Tint (WorldSpaceGroundShader)")]
        [SerializeField] private Color dayGroundTint = new Color(1.0f, 0.97f, 0.92f, 1f);
        [SerializeField] private Color duskGroundTint = new Color(1.0f, 0.64f, 0.62f, 1f);
        [SerializeField] private Color nightGroundTint = new Color(0.18f, 0.14f, 0.34f, 1f);

        public bool EnableViceCityMood => enableViceCityMood;

        /// <summary>
        /// Applies the authentic 1986 GTA Vice City (Miami Neon-Sunset) lighting palette,
        /// overriding any stale scene-serialized grey/amber colors when enableViceCityMood is active.
        /// </summary>
        public void ApplyViceCityLightingPalette()
        {
            // Dawn: Ocean Drive pastel coral-peach sunrise + lavender-aqua mist
            dawnSunColor = new Color(1.0f, 0.68f, 0.58f, 1f);
            dawnSunIntensity = 1.12f;
            dawnAmbientColor = new Color(0.48f, 0.42f, 0.58f, 1f);
            dawnCameraColor = new Color(0.24f, 0.16f, 0.32f, 1f);
            dawnGroundTint = new Color(1.0f, 0.87f, 0.84f, 1f);

            // Day: Sun-drenched Miami tropical ivory-gold sun + pastel Caribbean turquoise shadow bounce
            daySunColor = new Color(1.0f, 0.94f, 0.80f, 1f);
            daySunIntensity = 1.46f;
            dayAmbientColor = new Color(0.42f, 0.56f, 0.68f, 1f);
            dayGroundTint = new Color(1.0f, 0.97f, 0.92f, 1f);

            // Dusk: Iconic blazing Vice City tangerine-coral -> flamingo magenta sunset + orchid-violet shadows
            duskSunColor = new Color(1.0f, 0.48f, 0.34f, 1f);
            viceCityLateDuskSunColor = new Color(1.0f, 0.34f, 0.58f, 1f);
            duskSunIntensity = 1.24f;
            duskAmbientColor = new Color(0.48f, 0.25f, 0.52f, 1f);
            duskGroundTint = new Color(1.0f, 0.64f, 0.62f, 1f);

            // Night: Electric Ocean Drive midnight — vivid Vice cyan moonlight + royal ultraviolet ambient
            nightSunColor = new Color(0.28f, 0.58f, 1.0f, 1f);
            nightSunIntensity = 0.34f;
            nightAmbientColor = new Color(0.16f, 0.09f, 0.28f, 1f);
            nightGroundTint = new Color(0.18f, 0.14f, 0.34f, 1f);
        }

        /// <summary>
        /// Computes smooth, continuous, zero-GC phase blend weights (dawn + day + dusk + night = 1)
        /// purely deterministically from synced time so Host & Client match frame-for-frame.
        /// </summary>
        public void GetViceCityPhaseWeights(out float dawnW, out float dayW, out float duskW, out float nightW)
        {
            dawnW = 0f;
            dayW = 0f;
            duskW = 0f;
            nightW = 0f;

            float t = PhaseProgress;
            switch (_currentPhase)
            {
                case TimePhase.Day:
                    if (t < 0.36f)
                    {
                        // 06:00 - ~10:20: Cotton-candy Miami Dawn easing smoothly into Tropical Day
                        float u = Mathf.SmoothStep(0f, 1f, t / 0.36f);
                        dawnW = 1f - u;
                        dayW = u;
                    }
                    else if (t < 0.72f)
                    {
                        // ~10:20 - ~14:40: Peak sun-baked tropical Miami Day
                        dayW = 1f;
                    }
                    else
                    {
                        // ~14:40 - 18:00: Golden tropical afternoon warming smoothly into Vice City Sunset
                        float u = Mathf.SmoothStep(0f, 1f, (t - 0.72f) / 0.28f);
                        dayW = 1f - u * 0.50f;
                        duskW = u * 0.50f;
                    }
                    break;

                case TimePhase.Dusk:
                    if (t < 0.20f)
                    {
                        // Seamless handover from late afternoon into full blazing Miami Sunset
                        float u = Mathf.SmoothStep(0f, 1f, t / 0.20f);
                        dayW = (1f - u) * 0.50f;
                        duskW = 0.50f + u * 0.50f;
                    }
                    else if (t < 0.78f)
                    {
                        // Peak blazing orange-to-hot-pink Vice City Sunset
                        duskW = 1f;
                    }
                    else
                    {
                        // Deep magenta twilight sliding into electric Neon Midnight
                        float u = Mathf.SmoothStep(0f, 1f, (t - 0.78f) / 0.22f);
                        duskW = 1f - u * 0.50f;
                        nightW = u * 0.50f;
                    }
                    break;

                case TimePhase.Night:
                default:
                    if (t < 0.12f)
                    {
                        // Seamless handover from late magenta Dusk into deep Ocean Drive Midnight
                        float u = Mathf.SmoothStep(0f, 1f, t / 0.12f);
                        duskW = (1f - u) * 0.50f;
                        nightW = 0.50f + u * 0.50f;
                    }
                    else if (t < 0.86f)
                    {
                        // Pure Neon Ocean Drive Midnight
                        nightW = 1f;
                    }
                    else
                    {
                        // Pre-dawn Miami pastel blush rising before 06:00
                        float u = Mathf.SmoothStep(0f, 1f, (t - 0.86f) / 0.14f);
                        nightW = 1f - u * 0.45f;
                        dawnW = u * 0.45f;
                    }
                    break;
            }

            float sum = dawnW + dayW + duskW + nightW;
            if (sum > 0.0001f)
            {
                float inv = 1f / sum;
                dawnW *= inv;
                dayW *= inv;
                duskW *= inv;
                nightW *= inv;
            }
            else
            {
                dayW = 1f;
            }
        }

        [Header("Legacy Lighting Compatibility")]
        [SerializeField] private bool disableLegacyLighting = false;

        [Header("UI Reference")]
        [SerializeField] private TextMeshProUGUI timeText;

        private float _phaseTimer = 0f;
        private TimePhase _currentPhase = TimePhase.Day;
        private bool _isNight = false;

        private float _currentDarknessAlpha = 0f;
        private float _currentDuskAlpha = 0f;
        private Color _currentAmbientTint = Color.white;

        // Online Co-op Time Sync State
        private float _networkSyncSendTimer = 0f;
        private const float NetworkTimeSyncInterval = 2.0f;
        private bool _isApplyingNetworkTimeSync = false;

        private struct PendingNetworkTimeData
        {
            public bool hasData;
            public int dayCount;
            public TimePhase phase;
            public float phaseTimer;
            public float speedMultiplier;
            public bool snapVisuals;
        }
        private static PendingNetworkTimeData _pendingNetworkTime;

        public static void ClearPendingNetworkTimeSync()
        {
            _pendingNetworkTime = default;
        }

        public static void HandleIncomingTimeSync(int dayCount, byte phaseByte, float phaseTimer, float speedMultiplier, bool snapVisuals)
        {
            TimePhase phase = System.Enum.IsDefined(typeof(TimePhase), (int)phaseByte)
                ? (TimePhase)phaseByte
                : TimePhase.Day;

            if (Instance != null)
            {
                Instance.ApplyNetworkSyncedTime(dayCount, phase, phaseTimer, speedMultiplier, snapVisuals);
            }
            else
            {
                _pendingNetworkTime = new PendingNetworkTimeData
                {
                    hasData = true,
                    dayCount = Mathf.Max(1, dayCount),
                    phase = phase,
                    phaseTimer = Mathf.Max(0f, phaseTimer),
                    speedMultiplier = Mathf.Max(0.1f, speedMultiplier),
                    snapVisuals = snapVisuals
                };
            }
        }

        public void BroadcastTimeSyncFromHost(ulong? targetClientId = null, bool snapVisuals = false)
        {
            if (!TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost ||
                TheLastEmpire.Network.EmpireNetworkManager.Instance == null)
            {
                return;
            }

            int day = DayCount;
            byte phaseByte = (byte)_currentPhase;
            float timer = _phaseTimer;
            float speed = cycleSpeedMultiplier;

            TheLastEmpire.Network.EmpireNetworkManager.Instance.SendPacket(
                TheLastEmpire.Network.NetPacketType.DayNightTimeSync,
                w =>
                {
                    w.Write(day);
                    w.Write(phaseByte);
                    w.Write(timer);
                    w.Write(speed);
                    w.Write(snapVisuals);
                },
                targetClientId ?? ulong.MaxValue
            );
        }

        public void ApplyNetworkSyncedTime(int syncedDayCount, TimePhase syncedPhase, float syncedPhaseTimer, float syncedSpeedMultiplier, bool snapVisuals)
        {
            _isApplyingNetworkTimeSync = true;
            try
            {
                int safeDay = Mathf.Max(1, syncedDayCount);
                float safeSpeed = Mathf.Max(0.1f, syncedSpeedMultiplier);
                bool dayChanged = DayCount != safeDay;
                bool phaseChanged = _currentPhase != syncedPhase;

                DayCount = safeDay;
                cycleSpeedMultiplier = safeSpeed;

                if (phaseChanged)
                {
                    SetPhase(syncedPhase, snapVisuals);
                }

                float phaseDur = GetCurrentPhaseDuration();
                float clampedTimer = Mathf.Clamp(syncedPhaseTimer, 0f, Mathf.Max(0f, phaseDur - 0.02f));
                float drift = Mathf.Abs(_phaseTimer - clampedTimer);

                if (phaseChanged || dayChanged || snapVisuals || drift > 0.35f)
                {
                    _phaseTimer = clampedTimer;
                }

                if (snapVisuals)
                {
                    UpdateFades();
                    AtmosphericLightingController.Instance?.UpdateViceCityPostProcessingAndShaders(immediate: true);
                    if (TimeHUDController.Instance != null)
                    {
                        TimeHUDController.Instance.SnapToCurrentPhase();
                    }
                }
            }
            finally
            {
                _isApplyingNetworkTimeSync = false;
            }
        }

        public TimePhase CurrentPhase => _currentPhase;
        public bool IsNight => _isNight;
        public bool IsDusk => _currentPhase == TimePhase.Dusk;
        public bool IsDay => _currentPhase == TimePhase.Day;
        public int DayCount { get; private set; } = 1;

        public float CurrentDarknessAlpha => _currentDarknessAlpha;
        public float CurrentDuskAlpha => 0f;
        public Color CurrentAmbientTint => _currentAmbientTint;

        public bool DisableLegacyLighting
        {
            get => false;
            set
            {
                disableLegacyLighting = false;
                if (NightDarknessController.Instance != null)
                {
                    NightDarknessController.Instance.DisableDarknessOverlay = false;
                }
            }
        }

        public float CycleSpeedMultiplier
        {
            get => cycleSpeedMultiplier;
            set => cycleSpeedMultiplier = Mathf.Max(0.1f, value);
        }

        public float PhaseTimer => _phaseTimer;
        public float CurrentPhaseDuration => GetCurrentPhaseDuration();
        public float RemainingPhaseTime => Mathf.Max(0f, GetCurrentPhaseDuration() - _phaseTimer);
        public float DayDuration => dayDuration;
        public float DuskDuration => duskDuration;
        public float NightDuration => nightDuration;
        public TextMeshProUGUI TimeText => timeText;

        public float PhaseProgress
        {
            get
            {
                float duration = GetCurrentPhaseDuration();
                return Mathf.Clamp01(_phaseTimer / Mathf.Max(0.01f, duration));
            }
        }

        public event System.Action<bool> OnTimePhaseChanged;
        public event System.Action<TimePhase> OnPhaseChanged;

        private void Awake()
        {
            disableLegacyLighting = false;
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            if (enableViceCityMood)
            {
                ApplyViceCityLightingPalette();
            }

            // บังคับใช้รอบเวลา 360 วินาที (ความเร็วคงที่สม่ำเสมอ 15 วินาทีต่อ 1 ชม. ในเกม)
            if (Mathf.Abs((dayDuration + duskDuration + nightDuration) - 360f) > 0.5f)
            {
                ApplyUniformCycle(360f);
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
            if (!IsGameplaySceneActive())
            {
                // Returning to MainMenu: clear night darkness, dusk tint & global shaders so MainMenu lighting is untouched
                _currentPhase = TimePhase.Day;
                _phaseTimer = 0f;
                _isNight = false;
                _currentDarknessAlpha = 0f;
                _currentDuskAlpha = 0f;
                _currentAmbientTint = Color.white;
                PushShaderValues();
            }
            else
            {
                EnsureTimeHUDController();
            }
        }

        private void OnValidate()
        {
            if (fullDayDuration > 0f)
            {
                float secPerHour = fullDayDuration / 24f;
                dayDuration = secPerHour * 12f;
                duskDuration = secPerHour * 3f;
                nightDuration = secPerHour * 9f;
            }
        }

        private void OnEnable()
        {
            disableLegacyLighting = false;
            if (enableViceCityMood)
            {
                ApplyViceCityLightingPalette();
            }
            if (nightGroundTint == default || nightGroundTint.a < 0.01f) nightGroundTint = new Color(0.18f, 0.14f, 0.34f, 1f);
            if (duskGroundTint == default || duskGroundTint.a < 0.01f) duskGroundTint = new Color(1.0f, 0.64f, 0.62f, 1f);
            if (dawnGroundTint == default || dawnGroundTint.a < 0.01f) dawnGroundTint = new Color(1.0f, 0.87f, 0.84f, 1f);
            if (dawnSunColor == default || dawnSunColor.a < 0.01f) dawnSunColor = new Color(1.0f, 0.68f, 0.58f, 1f);
            if (dawnAmbientColor == default || dawnAmbientColor.a < 0.01f) dawnAmbientColor = new Color(0.48f, 0.42f, 0.58f, 1f);
            if (dawnCameraColor == default || dawnCameraColor.a < 0.01f) dawnCameraColor = new Color(0.24f, 0.16f, 0.32f, 1f);
            if (dawnSunriseSunAngle == default) dawnSunriseSunAngle = new Vector3(18f, -90f, 0f);
            if (dayGroundTint == default || dayGroundTint.a < 0.01f) dayGroundTint = new Color(1.0f, 0.97f, 0.92f, 1f);

            PushShaderValues();
        }

        private void Start()
        {
            disableLegacyLighting = false;
            if (NightDarknessController.Instance != null)
            {
                NightDarknessController.Instance.DisableDarknessOverlay = false;
            }

            if (_pendingNetworkTime.hasData && TheLastEmpire.Network.EmpireNetworkManager.IsOnlineClient)
            {
                var pending = _pendingNetworkTime;
                _pendingNetworkTime = default;
                ApplyNetworkSyncedTime(pending.dayCount, pending.phase, pending.phaseTimer, pending.speedMultiplier, true);
            }
            else
            {
                ResetDayCount();
            }
            EnsureTimeHUDController();
        }

        public void EnsureTimeHUDController()
        {
            if (TimeHUDController.Instance == null)
            {
                GameObject hudObj = GameObject.Find("Time_HUD");
                if (hudObj != null)
                {
                    TimeHUDController ctrl = hudObj.GetComponent<TimeHUDController>();
                    if (ctrl == null) ctrl = hudObj.AddComponent<TimeHUDController>();
                    ctrl.InitializeHUD();
                }
            }
        }

        public void ResetDayCount()
        {
            DayCount = 1;
            _phaseTimer = 0f;
            _currentPhase = TimePhase.Day;
            _isNight = false;
            _currentDarknessAlpha = 0f;
            _currentDuskAlpha = 0f;
            _currentAmbientTint = Color.white;

            PushShaderValues();

            if (timeText != null)
            {
                timeText.text = $"DAY ({Mathf.CeilToInt(dayDuration)}s)";
                timeText.color = enableViceCityMood ? new Color(1.0f, 0.58f, 0.78f) : new Color(1f, 0.85f, 0.2f);
            }
        }

        private float GetCurrentPhaseDuration()
        {
            switch (_currentPhase)
            {
                case TimePhase.Dusk: return duskDuration;
                case TimePhase.Night: return nightDuration;
                case TimePhase.Day:
                default: return dayDuration;
            }
        }

        private void Update()
        {
            if (!IsGameplaySceneActive())
            {
                if (_currentDarknessAlpha > 0f || _currentDuskAlpha > 0f)
                {
                    _currentDarknessAlpha = 0f;
                    _currentDuskAlpha = 0f;
                    _currentAmbientTint = Color.white;
                    PushShaderValues();
                }
                return;
            }

            _phaseTimer += Time.deltaTime * cycleSpeedMultiplier;
            float currentDuration = GetCurrentPhaseDuration();

            // Smooth transition for screen darkness, sun dimming, and ambient tint
            UpdateFades();

            // Keep camera background pure pitch black at the edge of the world (and inside building interiors)
            if (Camera.main != null)
            {
                if (keepWorldEdgePureBlack || BuildingInteriorManager.IsInsideInterior)
                {
                    if (Camera.main.clearFlags != CameraClearFlags.SolidColor)
                        Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    if (Camera.main.backgroundColor != Color.black)
                        Camera.main.backgroundColor = Color.black;
                }
                else
                {
                    Color targetCameraColor = GetTargetCameraColor();
                    Camera.main.backgroundColor = Color.Lerp(Camera.main.backgroundColor, targetCameraColor, Time.deltaTime * 2f);
                }
            }

            // Update UI
            UpdateUIText(currentDuration);

            // โหมด Online Client: รอ Host เป็นคนสั่งเปลี่ยนช่วงเวลา/วันเพื่อไม่ให้เวลาเหลื่อมกัน
            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineClient)
            {
                if (_phaseTimer >= currentDuration)
                {
                    _phaseTimer = Mathf.Max(0f, currentDuration - 0.05f);
                }
                return;
            }

            // Phase transition check (Singleplayer & Host)
            if (_phaseTimer >= currentDuration)
            {
                AdvancePhase();
            }

            // โหมด Online Host: ส่งซิงค์เวลาให้ Client ทุกเครื่องเป็นระยะ (ทุก 2 วินาที)
            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost)
            {
                _networkSyncSendTimer += Time.unscaledDeltaTime;
                if (_networkSyncSendTimer >= NetworkTimeSyncInterval)
                {
                    _networkSyncSendTimer = 0f;
                    BroadcastTimeSyncFromHost();
                }
            }
        }

        public void GetCurrentLightingTargets(out Color targetAmbient, out float targetIntensity, out Color targetColor, out Color targetTint)
        {
            float t = PhaseProgress;
            switch (_currentPhase)
            {
                case TimePhase.Dusk:
                    if (enableViceCityMood)
                    {
                        // Signature Vice City sunset progression: blazing tangerine-coral -> deep flamingo magenta twilight!
                        float sunsetSweep = Mathf.SmoothStep(0f, 1f, t);
                        targetColor = Color.Lerp(duskSunColor, viceCityLateDuskSunColor, sunsetSweep);
                        targetAmbient = Color.Lerp(duskAmbientColor, new Color(0.42f, 0.16f, 0.48f, 1f), sunsetSweep * 0.65f);
                        targetIntensity = Mathf.Lerp(duskSunIntensity, duskSunIntensity * 0.82f, sunsetSweep);
                        targetTint = Color.Lerp(duskGroundTint, new Color(0.96f, 0.50f, 0.72f, 1f), sunsetSweep * 0.70f);
                    }
                    else
                    {
                        targetAmbient = duskAmbientColor;
                        targetIntensity = duskSunIntensity;
                        targetColor = duskSunColor;
                        targetTint = duskGroundTint;
                    }
                    break;
                case TimePhase.Night:
                    targetAmbient = nightAmbientColor;
                    targetIntensity = nightSunIntensity;
                    targetColor = nightSunColor;
                    targetTint = nightGroundTint;
                    break;
                case TimePhase.Day:
                default:
                    // First half (0.0 to 0.42) is Dawn: Cotton-candy coral-pink Miami sunrise easing into bright tropical Day
                    if (t < 0.45f)
                    {
                        float dawnT = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                        targetAmbient = Color.Lerp(dawnAmbientColor, dayAmbientColor, dawnT);
                        targetIntensity = Mathf.Lerp(dawnSunIntensity, daySunIntensity, dawnT);
                        targetColor = Color.Lerp(dawnSunColor, daySunColor, dawnT);
                        targetTint = Color.Lerp(dawnGroundTint, dayGroundTint, dawnT);
                    }
                    else
                    {
                        // Second half (0.45 to 1.0) is Tropical Noon -> golden-coral Miami afternoon warming toward Dusk
                        float noonT = Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f);
                        float afternoonWarm = enableViceCityMood ? 0.46f : 0.35f;
                        targetAmbient = Color.Lerp(dayAmbientColor, duskAmbientColor, noonT * afternoonWarm);
                        targetIntensity = Mathf.Lerp(daySunIntensity, Mathf.Lerp(daySunIntensity, duskSunIntensity, 0.5f), noonT * 0.5f);
                        targetColor = Color.Lerp(daySunColor, duskSunColor, noonT * afternoonWarm);
                        targetTint = Color.Lerp(dayGroundTint, duskGroundTint, noonT * afternoonWarm);
                    }
                    break;
            }

            if (WeatherManager.Instance != null)
            {
                WeatherManager.Instance.ApplyWeatherLightingModifiers(ref targetAmbient, ref targetIntensity, ref targetColor, ref targetTint);
            }

            // Night Vision Goggles: amplify 3D scene lighting in crisp phosphor-green so enemies, walls, and roads are 100% clear at night
            if (NightCombatItemManager.Instance != null && NightCombatItemManager.Instance.IsNvgActive)
            {
                Color nvgAmbient = new Color(0.46f, 0.68f, 0.50f, 1f);
                Color nvgSunColor = new Color(0.76f, 1.00f, 0.80f, 1f);
                Color nvgGroundTint = new Color(0.72f, 1.00f, 0.76f, 1f);
                float nvgIntensity = Mathf.Max(daySunIntensity * 0.92f, 1.05f);

                targetAmbient = Color.Lerp(targetAmbient, nvgAmbient, 0.92f);
                targetIntensity = Mathf.Max(targetIntensity, nvgIntensity);
                targetColor = Color.Lerp(targetColor, nvgSunColor, 0.88f);
                targetTint = Color.Lerp(targetTint, nvgGroundTint, 0.90f);
            }
        }

        private void UpdateFades()
        {
            float targetDarkness = (_currentPhase == TimePhase.Night) ? 1.0f : 0.0f;
            bool nvgActive = NightCombatItemManager.Instance != null && NightCombatItemManager.Instance.IsNvgActive;
            float effectiveFadeSpeed = nvgActive ? Mathf.Max(fadeSpeed, 6.0f) : fadeSpeed;
            GetCurrentLightingTargets(out Color targetAmbient, out float targetIntensity, out Color targetColor, out Color targetTint);

            _currentDarknessAlpha = Mathf.MoveTowards(_currentDarknessAlpha, targetDarkness, Time.deltaTime * fadeSpeed);
            _currentDuskAlpha = 0f; // No legacy 2D dusk overlay; Dusk uses modern URP atmospheric sunlight & fog
            _currentAmbientTint = Color.Lerp(_currentAmbientTint, targetTint, Time.deltaTime * effectiveFadeSpeed * 1.5f);

            // Smoothly dim Directional Light (Sun) & Ambient Fill
            UpdateSunLight();

            PushShaderValues();
        }

        private void UpdateSunLight()
        {
            if (sceneDirectionalLight == null)
            {
                if (RenderSettings.sun != null)
                {
                    sceneDirectionalLight = RenderSettings.sun;
                }
                else
                {
                    Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                    foreach (var l in lights)
                    {
                        if (l != null && l.type == LightType.Directional)
                        {
                            sceneDirectionalLight = l;
                            break;
                        }
                    }
                }
            }

            GetCurrentLightingTargets(out Color targetAmbient, out float targetIntensity, out Color targetColor, out Color targetTint);

            bool nvgActive = NightCombatItemManager.Instance != null && NightCombatItemManager.Instance.IsNvgActive;
            float lightLerpSpeed = nvgActive ? Mathf.Max(fadeSpeed, 6.0f) : fadeSpeed;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, targetAmbient, Time.deltaTime * lightLerpSpeed);

            if (sceneDirectionalLight != null)
            {
                // Dynamic celestial path (smooth sun/moon rotation over the time of day)
                Quaternion targetRot = GetTargetSunRotation();
                sceneDirectionalLight.transform.rotation = Quaternion.Slerp(
                    sceneDirectionalLight.transform.rotation,
                    targetRot,
                    Time.deltaTime * Mathf.Max(2f, lightLerpSpeed)
                );

                sceneDirectionalLight.intensity = Mathf.MoveTowards(sceneDirectionalLight.intensity, targetIntensity, Time.deltaTime * lightLerpSpeed);
                sceneDirectionalLight.color = Color.Lerp(sceneDirectionalLight.color, targetColor, Time.deltaTime * lightLerpSpeed);
            }
        }

        public Quaternion GetTargetSunRotation()
        {
            if (!dynamicLightAngle)
            {
                return Quaternion.Euler(48f, -130f, 0f);
            }

            float t = PhaseProgress; // 0.0 to 1.0 within current phase
            switch (_currentPhase)
            {
                case TimePhase.Dusk:
                {
                    // Sunset descent: Long dramatic diagonal shadows
                    float pitch = Mathf.Lerp(duskStartSunAngle.x, duskSunsetSunAngle.x, t);
                    float yaw = Mathf.Lerp(duskStartSunAngle.y, duskSunsetSunAngle.y, t);
                    return Quaternion.Euler(pitch, yaw, 0f);
                }
                case TimePhase.Night:
                {
                    // Moonlight arc across the opposite side of the sky
                    float pitch = (t < 0.5f)
                        ? Mathf.Lerp(nightMoonriseAngle.x, nightMidnightAngle.x, t * 2f)
                        : Mathf.Lerp(nightMidnightAngle.x, nightDawnpinAngle.x, (t - 0.5f) * 2f);
                    float yaw = Mathf.Lerp(nightMoonriseAngle.y, nightDawnpinAngle.y, t);
                    return Quaternion.Euler(pitch, yaw, 0f);
                }
                case TimePhase.Day:
                default:
                {
                    // Dawn (Sunrise low in eastern horizon) -> Noon (peak height) -> Afternoon
                    if (t < 0.5f)
                    {
                        float dawnT = t * 2.0f;
                        float pitch = Mathf.Lerp(dawnSunriseSunAngle.x, dayNoonSunAngle.x, dawnT);
                        float yaw = Mathf.Lerp(dawnSunriseSunAngle.y, dayNoonSunAngle.y, dawnT);
                        return Quaternion.Euler(pitch, yaw, 0f);
                    }
                    else
                    {
                        float noonT = (t - 0.5f) * 2.0f;
                        float pitch = Mathf.Lerp(dayNoonSunAngle.x, dayAfternoonSunAngle.x, noonT);
                        float yaw = Mathf.Lerp(dayNoonSunAngle.y, dayAfternoonSunAngle.y, noonT);
                        return Quaternion.Euler(pitch, yaw, 0f);
                    }
                }
            }
        }

        private void PushShaderValues()
        {
            Shader.SetGlobalFloat("_GlobalDarknessAlpha", _currentDarknessAlpha);
            Shader.SetGlobalFloat("_GlobalDuskAlpha", 0f);
            Shader.SetGlobalColor("_GlobalAmbientTint", _currentAmbientTint);
        }

        private Color GetTargetCameraColor()
        {
            switch (_currentPhase)
            {
                case TimePhase.Dusk: return duskCameraColor;
                case TimePhase.Night: return nightCameraColor;
                case TimePhase.Day:
                default:
                    if (PhaseProgress < 0.5f)
                    {
                        float dawnT = PhaseProgress * 2.0f;
                        return Color.Lerp(dawnCameraColor, dayCameraColor, dawnT);
                    }
                    return dayCameraColor;
            }
        }

        /// <summary>
        /// Returns the current 24-hour in-game clock hour (0.0 to 24.0) with zero GC allocations.
        /// Dawn: 06:00 - 12:00, Noon: 12:00 - 18:00, Dusk: 18:00 - 21:00, Night: 21:00 - 06:00.
        /// </summary>
        public float GetGameHour24()
        {
            switch (_currentPhase)
            {
                case TimePhase.Day:
                    float dayProgress = PhaseProgress;
                    return dayProgress < 0.5f
                        ? (6.0f + (dayProgress * 2.0f) * 6.0f)
                        : (12.0f + ((dayProgress - 0.5f) * 2.0f) * 6.0f);

                case TimePhase.Dusk:
                    return 18.0f + PhaseProgress * 3.0f;

                case TimePhase.Night:
                    return (21.0f + PhaseProgress * 9.0f) % 24.0f;

                default:
                    return 6.0f;
            }
        }

        /// <summary>
        /// Converts the current cycle progress to a 24-hour in-game clock time string (e.g. "06:00" to "23:59").
        /// Dawn: 06:00 - 12:00, Noon: 12:00 - 18:00, Dusk: 18:00 - 21:00, Night: 21:00 - 06:00.
        /// </summary>
        public string GetClockTimeString(bool includeSeconds = false)
        {
            float totalHours = GetGameHour24();

            int hours = Mathf.FloorToInt(totalHours) % 24;
            float remainderMinutes = (totalHours - Mathf.Floor(totalHours)) * 60f;
            int minutes = Mathf.FloorToInt(remainderMinutes) % 60;

            if (includeSeconds)
            {
                int seconds = Mathf.FloorToInt((remainderMinutes - minutes) * 60f) % 60;
                return $"{hours:D2}:{minutes:D2}:{seconds:D2}";
            }

            return $"{hours:D2}:{minutes:D2}";
        }

        private int _lastUiClockMinute = -1;
        private int _lastUiPeriodIdx = -1;

        private void UpdateUIText(float currentDuration)
        {
            if (timeText == null) return;

            int periodIdx;
            Color labelColor;

            switch (_currentPhase)
            {
                case TimePhase.Dusk:
                    periodIdx = 2;
                    labelColor = enableViceCityMood ? new Color(1.0f, 0.33f, 0.62f) : new Color(1f, 0.55f, 0.20f); // Vice City hot sunset magenta-pink
                    break;
                case TimePhase.Night:
                    periodIdx = 3;
                    labelColor = enableViceCityMood ? new Color(0.18f, 0.93f, 1.0f) : new Color(0.50f, 0.80f, 1f); // Electric Vice City neon cyan
                    break;
                case TimePhase.Day:
                default:
                    if (PhaseProgress < 0.5f)
                    {
                        periodIdx = 0;
                        labelColor = enableViceCityMood ? new Color(1.0f, 0.58f, 0.78f) : new Color(1f, 0.88f, 0.42f); // Vice City pastel flamingo dawn
                    }
                    else
                    {
                        periodIdx = 1;
                        labelColor = enableViceCityMood ? new Color(1.0f, 0.91f, 0.44f) : new Color(1f, 0.98f, 0.55f); // Sunlit Miami tropical gold
                    }
                    break;
            }

            int clockMinute = Mathf.FloorToInt(GetGameHour24() * 60f);
            if (clockMinute == _lastUiClockMinute && periodIdx == _lastUiPeriodIdx) return;
            _lastUiClockMinute = clockMinute;
            _lastUiPeriodIdx = periodIdx;

            timeText.text = GetClockTimeString();
            timeText.color = labelColor;
        }

        public void AdvancePhase(bool snapVisuals = false)
        {
            _phaseTimer = 0f;

            switch (_currentPhase)
            {
                case TimePhase.Day:
                    SetPhase(TimePhase.Dusk, snapVisuals);
                    break;
                case TimePhase.Dusk:
                    SetPhase(TimePhase.Night, snapVisuals);
                    break;
                case TimePhase.Night:
                    DayCount++;
                    SetPhase(TimePhase.Day, snapVisuals);
                    break;
                default:
                    SetPhase(TimePhase.Day, snapVisuals);
                    break;
            }
        }

        public void FastForward(float seconds)
        {
            _phaseTimer += seconds;
            float currentDuration = GetCurrentPhaseDuration();
            if (_phaseTimer >= currentDuration)
            {
                AdvancePhase();
            }
        }

        public void SetPhase(TimePhase newPhase, bool snapVisuals = false)
        {
            _currentPhase = newPhase;
            _phaseTimer = 0f;

            bool wasNight = _isNight;
            _isNight = (_currentPhase == TimePhase.Night);

            if (snapVisuals)
            {
                _currentDarknessAlpha = (_currentPhase == TimePhase.Night) ? 1.0f : 0.0f;
                _currentDuskAlpha = 0f;
                _currentAmbientTint = (_currentPhase == TimePhase.Night) ? nightGroundTint : (_currentPhase == TimePhase.Dusk ? duskGroundTint : dayGroundTint);

                Color targetAmbient;
                float targetIntensity;
                Color targetColor;

                switch (_currentPhase)
                {
                    case TimePhase.Dusk:
                        targetAmbient = duskAmbientColor;
                        targetIntensity = duskSunIntensity;
                        targetColor = duskSunColor;
                        break;
                    case TimePhase.Night:
                        targetAmbient = nightAmbientColor;
                        targetIntensity = nightSunIntensity;
                        targetColor = nightSunColor;
                        break;
                    case TimePhase.Day:
                    default:
                        targetAmbient = dayAmbientColor;
                        targetIntensity = daySunIntensity;
                        targetColor = daySunColor;
                        break;
                }

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = targetAmbient;

                if (sceneDirectionalLight != null)
                {
                    sceneDirectionalLight.transform.rotation = GetTargetSunRotation();
                    sceneDirectionalLight.intensity = targetIntensity;
                    sceneDirectionalLight.color = targetColor;
                }

                PushShaderValues();

                if (Camera.main != null)
                {
                    if (keepWorldEdgePureBlack || BuildingInteriorManager.IsInsideInterior)
                    {
                        Camera.main.clearFlags = CameraClearFlags.SolidColor;
                        Camera.main.backgroundColor = Color.black;
                    }
                    else
                    {
                        Camera.main.backgroundColor = GetTargetCameraColor();
                    }
                }

                if (TimeHUDController.Instance != null)
                {
                    TimeHUDController.Instance.SnapToCurrentPhase();
                }

                AtmosphericLightingController.Instance?.UpdateViceCityPostProcessingAndShaders(immediate: true);
            }

            if (wasNight != _isNight)
            {
                OnTimePhaseChanged?.Invoke(_isNight);
            }
            OnPhaseChanged?.Invoke(_currentPhase);

            if (!_isApplyingNetworkTimeSync && TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost)
            {
                _networkSyncSendTimer = 0f;
                BroadcastTimeSyncFromHost(null, snapVisuals);
            }

            Debug.Log($"[DayNightManager] Phase changed to {_currentPhase}. Day: {DayCount}");
        }

        public void SetDayCount(int day)
        {
            DayCount = Mathf.Max(1, day);
        }

        public void AddDays(int delta)
        {
            DayCount = Mathf.Max(1, DayCount + delta);
        }


        /// <summary>
        /// ตั้งค่ารอบเวลา 24 ชั่วโมงในเกมให้เดินด้วยความเร็วคงที่สม่ำเสมอตลอดทั้งวัน
        /// เช่น 360 วินาที = 15 วินาทีต่อ 1 ชั่วโมงในเกม
        /// กลางวัน (06:00 - 18:00 = 12 ชม.) = 180 วินาที
        /// พลบค่ำ (18:00 - 21:00 = 3 ชม.) = 45 วินาที
        /// กลางคืน (21:00 - 06:00 = 9 ชม.) = 135 วินาที
        /// </summary>
        public void ApplyUniformCycle(float totalSeconds = 360f)
        {
            fullDayDuration = totalSeconds;
            float secPerHour = totalSeconds / 24f; // 15s / in-game hour
            dayDuration = secPerHour * 12f;       // 180s (12 hours)
            duskDuration = secPerHour * 3f;       // 45s (3 hours)
            nightDuration = secPerHour * 9f;      // 135s (9 hours)
            Debug.Log($"[DayNightManager] Uniform 24h cycle applied: Total={totalSeconds}s (Day={dayDuration}s, Dusk={duskDuration}s, Night={nightDuration}s, {secPerHour:F1}s/hour)");
        }

        public void SetCycleDurations(float day, float dusk, float night)
        {
            dayDuration = Mathf.Max(1f, day);
            duskDuration = Mathf.Max(1f, dusk);
            nightDuration = Mathf.Max(1f, night);
            fullDayDuration = dayDuration + duskDuration + nightDuration;
            Debug.Log($"[DayNightManager] Cycle updated: Day={dayDuration}s, Dusk={duskDuration}s, Night={nightDuration}s (Total={fullDayDuration}s)");
        }
        public void ToggleTimePhase()
        {
            AdvancePhase();
        }
    }
}
