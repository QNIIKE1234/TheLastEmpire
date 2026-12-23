using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TheLastEmpire.Network;

namespace TheLastEmpire
{
    /// <summary>
    /// Manages atmospheric lighting, golden sunlight angles, volumetric procedural ground mist with stationary world-space sun shafts,
    /// airborne micro-dust motes, and post-processing without blinding the top-down camera view or causing polygon clipping.
    /// </summary>
    [ExecuteAlways]
    public class AtmosphericLightingController : MonoBehaviour
    {
        public static AtmosphericLightingController Instance { get; private set; }

        [Header("GTA Vice City Mood & Tone (1986 Miami Neon-Sunset)")]
        [Tooltip("Activates authentic GTA Vice City dynamic SplitToning, WhiteBalance, soft Trails-style Bloom, neon mist, and shader color grading.")]
        [SerializeField] private bool enableViceCityMood = true;
        [Range(0f, 1.25f)]
        [SerializeField] private float viceCityMoodIntensity = 1.0f;

        [Header("Sun & Directional Light")]
        [SerializeField] private Light sunLight;
        [Tooltip("Sun pitch angle (deg) for diagonal shadows")]
        [Range(10f, 60f)]
        [SerializeField] private float sunPitchAngle = 28f;
        [Range(-180f, 180f)]
        [SerializeField] private float sunYawAngle = -140f;
        [SerializeField] private Color goldenSunColor = new Color(1.0f, 0.90f, 0.76f, 1.0f);
        [SerializeField] private float sunIntensity = 1.46f;

        [Header("Procedural Volumetric Ground Mist (Vice City Tropical Haze & Neon Night Mist)")]
        [Tooltip("Spawns a swirling, translucent procedural mist plane that hugs the ground")]
        [SerializeField] private bool enableGroundMist = true;
        [Tooltip("Height above ground where mist plane hovers (meters)")]
        [Range(0.05f, 0.8f)]
        [SerializeField] private float groundMistHeight = 0.20f;
        [Tooltip("Ground mist plane size in meters (large enough to seamlessly cover camera view)")]
        [Range(40f, 120f)]
        [SerializeField] private float groundMistSize = 75f;
        [Tooltip("Warm Miami pastel peach-pink daylight haze")]
        [SerializeField] private Color dayGroundMistColor = new Color(1.0f, 0.84f, 0.82f, 0.19f);
        [Tooltip("Iconic Vice City blazing flamingo-coral / magenta sunset mist")]
        [SerializeField] private Color duskGroundMistColor = new Color(1.0f, 0.42f, 0.62f, 0.27f);
        [Tooltip("Ocean Drive midnight electric neon cyan-violet mist")]
        [SerializeField] private Color nightGroundMistColor = new Color(0.32f, 0.24f, 0.82f, 0.19f);
        [SerializeField] private Material groundMistMaterial;

        [Header("Distance Fog (Disabled by default to prevent top-down viewport blinding)")]
        [SerializeField] private bool enableFog = false;
        [SerializeField] private Color goldenFogColor = new Color(1.0f, 0.80f, 0.82f, 1.0f);
        [SerializeField] private Color duskFogColor = new Color(0.96f, 0.40f, 0.60f, 1.0f);
        [SerializeField] private Color nightFogColor = new Color(0.14f, 0.08f, 0.28f, 1.0f);
        [Range(15f, 60f)]
        [SerializeField] private float fogStartDistance = 40.0f;
        [Range(50f, 150f)]
        [SerializeField] private float fogEndDistance = 90.0f;

        [Header("Airborne Micro-Dust Particles (Miami Sunlit Shimmer & Neon Night Motes)")]
        [SerializeField] private bool enableDustMotes = true;
        [Range(40, 320)]
        [SerializeField] private int dustMoteCount = 200;
        [Range(0.04f, 0.3f)]
        [SerializeField] private float dustMoteSize = 0.085f;
        [SerializeField] private Color dayDustColor = new Color(1.0f, 0.88f, 0.78f, 0.54f);
        [SerializeField] private Color duskDustColor = new Color(1.0f, 0.50f, 0.72f, 0.58f);
        [SerializeField] private Color nightDustColor = new Color(0.34f, 0.88f, 1.0f, 0.42f);
        [SerializeField] private Material dustMoteMaterial;

        [Header("Soft Billowing Dust Puffs (กลุ่มควันฝุ่นฟุ้งบางๆ ลอยขยายตัว)")]
        [SerializeField] private bool enableDustPuffs = true;
        [Range(8, 48)]
        [SerializeField] private int dustPuffCount = 28;
        [Range(0.8f, 3.5f)]
        [SerializeField] private float dustPuffSize = 2.1f;

        [Header("Windblown Ruin Debris (เศษใบไม้แห้ง กระดาษ ขี้เถ้าปลิวตามลม)")]
        [SerializeField] private bool enableWindDebris = true;
        [Range(4, 32)]
        [SerializeField] private int windDebrisCount = 16;
        [Range(0.08f, 0.35f)]
        [SerializeField] private float windDebrisSize = 0.18f;
        [SerializeField] private Vector2 windDirection = new Vector2(1.0f, 0.32f);
        [Range(0.2f, 2.0f)]
        [SerializeField] private float windGustStrength = 1.0f;

        [Header("Dust Control & Random Wind Cycle (ควบคุมเปิด-ปิดฝุ่น & สุ่มเปิด-ปิดอัตโนมัติ)")]
        [SerializeField] private bool dustMasterEnabled = true;
        [SerializeField] private bool enableRandomDustCycle = true;
        [Range(0.15f, 0.85f)]
        [SerializeField] private float randomDustOnChance = 0.52f;
        [Range(10f, 60f)]
        [SerializeField] private float randomDustWindowSeconds = 26f;

        [Header("Post-Processing & Volume")]
        [SerializeField] private VolumeProfile targetVolumeProfile;

        public bool DustEnabled
        {
            get => dustMasterEnabled;
            set => SetDustEnabled(value);
        }

        public void SetDustEnabled(bool enabled)
        {
            dustMasterEnabled = enabled;
            if (!enabled)
            {
                StopAndHideAllDustSystems();
            }
        }

        // Global Shader Property IDs for GTA Vice City Mood & Tone
        private static readonly int PropViceCityStrength = Shader.PropertyToID("_GlobalViceCityStrength");
        private static readonly int PropViceCityShadowTint = Shader.PropertyToID("_GlobalViceCityShadowTint");
        private static readonly int PropViceCityHighlightTint = Shader.PropertyToID("_GlobalViceCityHighlightTint");
        private static readonly int PropViceCityRimColor = Shader.PropertyToID("_GlobalViceCityRimColor");
        private static readonly int PropViceCityNightFactor = Shader.PropertyToID("_GlobalViceCityNightFactor");

        private Volume _sceneGlobalVolume;
        private VolumeProfile _cachedRuntimeProfile;
        private Camera _lastConfiguredCamera;
        private ColorAdjustments _volColorAdj;
        private Bloom _volBloom;
        private SplitToning _volSplitToning;
        private WhiteBalance _volWhiteBalance;
        private Vignette _volVignette;
        private ChromaticAberration _volChromaticAberration;
        private FilmGrain _volFilmGrain;
        private ShadowsMidtonesHighlights _volSMH;
        private Tonemapping _volTonemapping;
        private float _nvgNeutralizeBlend = 0f;

        private ParticleSystem _dustParticleSystem;
        private ParticleSystem _dustPuffParticleSystem;
        private ParticleSystem _windDebrisParticleSystem;
        private GameObject _groundMistObject;
        private Material _instancedGroundMistMaterial;
        private Material _instancedDustMaterial;
        private Material _dustPuffMaterial;
        private Texture2D _dustPuffTexture;
        private Material _windDebrisMaterial;
        private Texture2D _windDebrisAtlas;
        private float _dustWeatherVisibility = 1f;
        private float _randomDustCycleAlpha = 1f;
        private bool _dustBoxInInteriorMode = false;
        private float _movementDustCheckTimer = 0f;
        private readonly Dictionary<int, Vector3> _trackedPlayerPositions = new Dictionary<int, Vector3>(4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInit()
        {
            if (Instance == null && Application.isPlaying)
            {
                AtmosphericLightingController existing = Object.FindFirstObjectByType<AtmosphericLightingController>();
                if (existing == null)
                {
                    GameObject go = new GameObject("AtmosphericLightingController");
                    go.AddComponent<AtmosphericLightingController>();
                    DontDestroyOnLoad(go);
                }
            }
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (Instance == null)
                {
                    Instance = this;
                    DontDestroyOnLoad(gameObject);
                    SceneManager.sceneLoaded += HandleSceneLoaded;
                }
                else if (Instance != this)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            if (enableViceCityMood)
            {
                ApplyViceCityAtmospherePalette();
            }

            DestroyLegacyGodRayContainers();
            if (!Application.isPlaying || IsGameplaySceneActive())
            {
                FindOrCreateReferences();
            }
            else
            {
                ResetGlobalViceCityShaders();
            }
        }

        public bool EnableViceCityMood => enableViceCityMood;

        /// <summary>
        /// Applies the authentic GTA Vice City (1986 Miami Neon-Sunset) atmospheric mist, dust, and sun defaults.
        /// </summary>
        public void ApplyViceCityAtmospherePalette()
        {
            sunPitchAngle = 28f;
            sunYawAngle = -140f;
            goldenSunColor = new Color(1.0f, 0.90f, 0.76f, 1.0f);
            sunIntensity = 1.46f;

            dayGroundMistColor = new Color(1.0f, 0.84f, 0.82f, 0.19f);
            duskGroundMistColor = new Color(1.0f, 0.42f, 0.62f, 0.27f);
            nightGroundMistColor = new Color(0.32f, 0.24f, 0.82f, 0.19f);

            goldenFogColor = new Color(1.0f, 0.80f, 0.82f, 1.0f);
            duskFogColor = new Color(0.96f, 0.40f, 0.60f, 1.0f);
            nightFogColor = new Color(0.14f, 0.08f, 0.28f, 1.0f);

            dayDustColor = new Color(1.0f, 0.88f, 0.78f, 0.54f);
            duskDustColor = new Color(1.0f, 0.50f, 0.72f, 0.58f);
            nightDustColor = new Color(0.34f, 0.88f, 1.0f, 0.42f);
        }

        public static void ResetGlobalViceCityShaders()
        {
            Shader.SetGlobalFloat(PropViceCityStrength, 0f);
            Shader.SetGlobalColor(PropViceCityShadowTint, new Color(0.50f, 0.50f, 0.55f, 1f));
            Shader.SetGlobalColor(PropViceCityHighlightTint, Color.white);
            Shader.SetGlobalColor(PropViceCityRimColor, Color.black);
            Shader.SetGlobalFloat(PropViceCityNightFactor, 0f);
        }

        private void OnDestroy()
        {
            if (Application.isPlaying && Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
            }
        }

        private static bool IsGameplaySceneActive()
        {
            if (!Application.isPlaying) return true;
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName)) return false;
            return sceneName.IndexOf("Gameplay", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void SetAtmosphereVisualsVisible(bool visible)
        {
            if (_groundMistObject != null && _groundMistObject.activeSelf != visible)
            {
                _groundMistObject.SetActive(visible);
            }
            if (_dustParticleSystem != null)
            {
                if (visible)
                {
                    if (!_dustParticleSystem.gameObject.activeSelf) _dustParticleSystem.gameObject.SetActive(true);
                    if (!_dustParticleSystem.isPlaying) _dustParticleSystem.Play();
                }
                else
                {
                    _dustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (_dustParticleSystem.gameObject.activeSelf) _dustParticleSystem.gameObject.SetActive(false);
                }
            }
            if (_dustPuffParticleSystem != null)
            {
                if (visible)
                {
                    if (!_dustPuffParticleSystem.gameObject.activeSelf) _dustPuffParticleSystem.gameObject.SetActive(true);
                    if (!_dustPuffParticleSystem.isPlaying) _dustPuffParticleSystem.Play();
                }
                else
                {
                    _dustPuffParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (_dustPuffParticleSystem.gameObject.activeSelf) _dustPuffParticleSystem.gameObject.SetActive(false);
                }
            }
            if (_windDebrisParticleSystem != null)
            {
                if (visible)
                {
                    if (!_windDebrisParticleSystem.gameObject.activeSelf) _windDebrisParticleSystem.gameObject.SetActive(true);
                    if (!_windDebrisParticleSystem.isPlaying) _windDebrisParticleSystem.Play();
                }
                else
                {
                    _windDebrisParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (_windDebrisParticleSystem.gameObject.activeSelf) _windDebrisParticleSystem.gameObject.SetActive(false);
                }
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
                ResetGlobalViceCityShaders();
                if (_sceneGlobalVolume != null && _sceneGlobalVolume.gameObject.transform.IsChildOf(transform))
                {
                    _sceneGlobalVolume.weight = 0f;
                }
                return;
            }

            if (enableViceCityMood)
            {
                ApplyViceCityAtmospherePalette();
            }

            if (_sceneGlobalVolume != null && !_sceneGlobalVolume.transform.IsChildOf(transform))
            {
                _sceneGlobalVolume = null;
                _cachedRuntimeProfile = null;
            }
            _lastConfiguredCamera = null;
            DestroyLegacyGodRayContainers();
            FindOrCreateReferences();
            ApplyAtmosphere();
            SetupCameraAndVolume();
            SetupGroundMist();
            SetupDustMotes();
            SetupDustPuffs();
            SetupWindDebris();
            SetAtmosphereVisualsVisible(true);
            UpdateViceCityPostProcessingAndShaders(immediate: true);
        }

        private void Start()
        {
            DestroyLegacyGodRayContainers();
            if (Application.isPlaying && !IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
                ResetGlobalViceCityShaders();
                return;
            }
            if (enableViceCityMood) ApplyViceCityAtmospherePalette();
            ApplyAtmosphere();
            SetupCameraAndVolume();
            SetupGroundMist();
            SetupDustMotes();
            SetupDustPuffs();
            SetupWindDebris();
            UpdateViceCityPostProcessingAndShaders(immediate: true);
        }

        private void OnEnable()
        {
            DestroyLegacyGodRayContainers();
            if (Application.isPlaying && !IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
                ResetGlobalViceCityShaders();
                return;
            }
            if (enableViceCityMood) ApplyViceCityAtmospherePalette();
            ApplyAtmosphere();
            SetupGroundMist();
            SetupDustMotes();
            SetupDustPuffs();
            SetupWindDebris();
            if (Application.isPlaying)
            {
                SetupCameraAndVolume();
                UpdateViceCityPostProcessingAndShaders(immediate: true);
            }
        }

        private void Update()
        {
            if (Application.isPlaying && !IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
                ResetGlobalViceCityShaders();
                return;
            }

            Transform followTarget = Camera.main != null ? Camera.main.transform : transform;
            if (followTarget != null)
            {
                Vector3 camPos = followTarget.position;

                // Keep ground mist plane hovering right above ground beneath camera
                if (_groundMistObject != null)
                {
                    _groundMistObject.transform.position = new Vector3(camPos.x, groundMistHeight, camPos.z);
                    _groundMistObject.transform.localScale = new Vector3(groundMistSize, groundMistSize, 1f);
                }

                // Keep micro-dust particulate volume centered around camera view (or player inside cutaway rooms)
                Vector3 dustCenter = camPos;
                if (BuildingInteriorManager.IsInsideInterior && PlayerRegistry.LocalPlayer != null)
                {
                    dustCenter = PlayerRegistry.LocalPlayer.transform.position;
                }

                if (_dustParticleSystem != null)
                {
                    Vector3 dustPos = dustCenter;
                    dustPos.y = BuildingInteriorManager.IsInsideInterior ? 1.5f : 1.9f;
                    _dustParticleSystem.transform.position = dustPos;
                }

                if (_dustPuffParticleSystem != null)
                {
                    Vector3 puffPos = dustCenter;
                    puffPos.y = BuildingInteriorManager.IsInsideInterior ? 1.1f : 1.4f;
                    _dustPuffParticleSystem.transform.position = puffPos;
                }

                // Keep windblown debris emitter slightly upwind of camera view
                if (_windDebrisParticleSystem != null)
                {
                    Vector2 dir = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : new Vector2(0.95f, 0.31f);
                    Vector3 debrisPos = new Vector3(camPos.x - dir.x * 4.5f, 1.6f, camPos.z - dir.y * 4.5f);
                    _windDebrisParticleSystem.transform.position = debrisPos;
                }
            }

            // Sync with DayNightManager (includes dynamic GTA Vice City post-processing & shader globals)
            if (Application.isPlaying)
            {
                UpdateViceCityPostProcessingAndShaders(immediate: false);
                if (DayNightManager.Instance != null)
                {
                    SyncWithDayNightCycle();
                }
            }

            // Kick up localized "shaken-blanket" dust bursts when local or nearby Co-op players sprint/dash
            if (Application.isPlaying)
            {
                UpdateMovementDustKickup();
            }
        }

        public void DestroyLegacyGodRayContainers()
        {
            if (!gameObject.scene.isLoaded) return;
            try
            {
                var old1 = GameObject.Find("VolumetricGodRaysContainer");
                if (old1 != null)
                {
                    if (Application.isPlaying) Destroy(old1);
                    else DestroyImmediate(old1);
                }

                var oldShafts = GameObject.Find("VolumetricSunShafts");
                if (oldShafts != null)
                {
                    if (Application.isPlaying) Destroy(oldShafts);
                    else DestroyImmediate(oldShafts);
                }

                Transform child1 = transform.Find("VolumetricGodRaysContainer");
                if (child1 != null)
                {
                    if (Application.isPlaying) Destroy(child1.gameObject);
                    else DestroyImmediate(child1.gameObject);
                }

                Transform childShafts = transform.Find("VolumetricSunShafts");
                if (childShafts != null)
                {
                    if (Application.isPlaying) Destroy(childShafts.gameObject);
                    else DestroyImmediate(childShafts.gameObject);
                }
            }
            catch {}
        }

        private void FindOrCreateReferences()
        {
            if (sunLight == null)
            {
                Light[] allLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in allLights)
                {
                    if (l != null && l.type == LightType.Directional)
                    {
                        sunLight = l;
                        break;
                    }
                }
            }

            if (groundMistMaterial == null)
            {
                Shader s = Shader.Find("Custom/ProceduralGroundMist");
                if (s != null) groundMistMaterial = new Material(s);
            }

            if (dustMoteMaterial == null)
            {
                Shader s = Shader.Find("Custom/AtmosphericDustMote");
                if (s != null) dustMoteMaterial = new Material(s);
            }

            if (targetVolumeProfile == null)
            {
                targetVolumeProfile = AddressableManager.LoadAsset<VolumeProfile>("Settings/DefaultVolumeProfile");
            }
        }

        public void ApplyAtmosphere()
        {
            if (sunLight != null)
            {
                if (DayNightManager.Instance == null || !Application.isPlaying)
                {
                    sunLight.transform.rotation = Quaternion.Euler(sunPitchAngle, sunYawAngle, 0f);
                    sunLight.color = goldenSunColor;
                    sunLight.intensity = sunIntensity;
                }

                sunLight.shadows = LightShadows.Soft;
                sunLight.shadowResolution = LightShadowResolution.FromQualitySettings;
                sunLight.shadowNormalBias = 0.4f;
                sunLight.shadowBias = 0.05f;
            }

            if (enableFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = fogStartDistance;
                RenderSettings.fogEndDistance = fogEndDistance;
                RenderSettings.fogColor = goldenFogColor;
            }
            else
            {
                RenderSettings.fog = false;
            }
        }

        private void EnsureCameraPostProcessingEnabled()
        {
            Camera cam = Camera.main;
            if (cam != null && cam != _lastConfiguredCamera)
            {
                _lastConfiguredCamera = cam;
                UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.requiresDepthTexture = true;
                    camData.requiresColorTexture = false;
                }
            }
        }

        private void SetupCameraAndVolume()
        {
            EnsureCameraPostProcessingEnabled();

            if (_sceneGlobalVolume == null)
            {
                Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
                foreach (var v in volumes)
                {
                    if (v.isGlobal)
                    {
                        _sceneGlobalVolume = v;
                        break;
                    }
                }

                if (_sceneGlobalVolume == null)
                {
                    GameObject volObj = new GameObject("AtmosphericGlobalVolume");
                    volObj.transform.SetParent(transform);
                    _sceneGlobalVolume = volObj.AddComponent<Volume>();
                    _sceneGlobalVolume.isGlobal = true;
                    _sceneGlobalVolume.priority = 10f;
                    _sceneGlobalVolume.weight = 1f;
                }
            }

            if (_sceneGlobalVolume != null)
            {
                _sceneGlobalVolume.priority = Mathf.Max(_sceneGlobalVolume.priority, 10f);
                _sceneGlobalVolume.weight = 1f;
                if (_sceneGlobalVolume.sharedProfile == null)
                {
                    _sceneGlobalVolume.sharedProfile = targetVolumeProfile != null
                        ? targetVolumeProfile
                        : ScriptableObject.CreateInstance<VolumeProfile>();
                }

                // In Play Mode, accessing .profile safely instantiates a runtime clone so we never dirty the asset on disk.
                VolumeProfile profile = Application.isPlaying ? _sceneGlobalVolume.profile : _sceneGlobalVolume.sharedProfile;
                _cachedRuntimeProfile = profile;
                CacheOrAddVolumeComponents(profile);

                if (enableViceCityMood)
                {
                    UpdateViceCityPostProcessingAndShaders(immediate: true);
                }
                else
                {
                    if (_volColorAdj != null)
                    {
                        _volColorAdj.active = true;
                        _volColorAdj.contrast.Override(2f);
                        _volColorAdj.colorFilter.Override(Color.white);
                        _volColorAdj.postExposure.Override(0.08f);
                    }
                    if (_volBloom != null)
                    {
                        _volBloom.active = true;
                        _volBloom.threshold.Override(0.90f);
                        _volBloom.intensity.Override(0.40f);
                        _volBloom.scatter.Override(0.70f);
                    }
                }
            }
        }

        private void CacheOrAddVolumeComponents(VolumeProfile profile)
        {
            if (profile == null) return;

            if (!profile.TryGet(out _volTonemapping)) _volTonemapping = profile.Add<Tonemapping>(true);
            if (!profile.TryGet(out _volColorAdj)) _volColorAdj = profile.Add<ColorAdjustments>(true);
            if (!profile.TryGet(out _volBloom)) _volBloom = profile.Add<Bloom>(true);
            if (!profile.TryGet(out _volSplitToning)) _volSplitToning = profile.Add<SplitToning>(true);
            if (!profile.TryGet(out _volWhiteBalance)) _volWhiteBalance = profile.Add<WhiteBalance>(true);
            if (!profile.TryGet(out _volVignette)) _volVignette = profile.Add<Vignette>(true);
            if (!profile.TryGet(out _volChromaticAberration)) _volChromaticAberration = profile.Add<ChromaticAberration>(true);
            if (!profile.TryGet(out _volFilmGrain)) _volFilmGrain = profile.Add<FilmGrain>(true);
            if (!profile.TryGet(out _volSMH)) _volSMH = profile.Add<ShadowsMidtonesHighlights>(true);
        }

        /// <summary>
        /// Drives authentic 1986 GTA Vice City (Miami Neon-Sunset) URP Volume post-processing and global shader
        /// color uniforms smoothly across Dawn / Tropical Day / Blazing Sunset / Electric Neon Midnight.
        /// 100% deterministic from Host-synced DayNightManager + WeatherManager state for perfect Co-op parity.
        /// </summary>
        public void UpdateViceCityPostProcessingAndShaders(bool immediate = false)
        {
            if (!enableViceCityMood || viceCityMoodIntensity <= 0.001f)
            {
                ResetGlobalViceCityShaders();
                return;
            }

            if (_sceneGlobalVolume == null || _cachedRuntimeProfile == null)
            {
                SetupCameraAndVolume();
                if (_cachedRuntimeProfile == null) return;
            }
            EnsureCameraPostProcessingEnabled();

            // 1. Sample synced Time-of-Day weights (zero-GC, identical on Host and Clients)
            float dawnW = 0f, dayW = 1f, duskW = 0f, nightW = 0f;
            float duskSweep = 0f;
            DayNightManager dn = DayNightManager.Instance;
            if (dn != null)
            {
                dn.GetViceCityPhaseWeights(out dawnW, out dayW, out duskW, out nightW);
                if (dn.IsDusk) duskSweep = Mathf.SmoothStep(0f, 1f, dn.PhaseProgress);
                else if (dn.IsNight) duskSweep = 1f;
            }

            bool isInsideInterior = BuildingInteriorManager.IsInsideInterior;
            bool nvgActive = NightCombatItemManager.Instance != null && NightCombatItemManager.Instance.IsNvgActive;
            float rainOrStorm = 0f;
            float snowOrBlizz = 0f;
            if (WeatherManager.Instance != null && !isInsideInterior)
            {
                rainOrStorm = Mathf.Clamp01(WeatherManager.Instance.RainIntensity + WeatherManager.Instance.StormIntensity);
                snowOrBlizz = Mathf.Clamp01(WeatherManager.Instance.SnowParticleIntensity + WeatherManager.Instance.BlizzardIntensity);
            }

            // Smoothly neutralize Vice City tinting while Tactical Phosphor-Green NVG is active
            float targetNvgNeutral = nvgActive ? 1f : 0f;
            _nvgNeutralizeBlend = immediate
                ? targetNvgNeutral
                : Mathf.MoveTowards(_nvgNeutralizeBlend, targetNvgNeutral, Time.deltaTime * 6.0f);

            float moodStrength = Mathf.Clamp01(viceCityMoodIntensity) * (1f - _nvgNeutralizeBlend);
            // Indoors keeps rich Vice City grading slightly gentler so room details & loot stay razor sharp
            float indoorScale = isInsideInterior ? 0.78f : 1.0f;
            float effStrength = moodStrength * indoorScale;

            // --- A. ColorAdjustments (Sun-drenched Miami vibrance + cinematic ACES contrast) ---
            float postExp = (dawnW * 0.14f + dayW * 0.15f + duskW * 0.16f + nightW * 0.10f) * moodStrength;
            float contrast = (dawnW * 13f + dayW * 14f + duskW * 18f + nightW * 20f) * effStrength;
            float saturation = (dawnW * 26f + dayW * 24f + duskW * 32f + nightW * 28f) * effStrength;
            // Slightly soften saturation during Winter snow so white snow reads clean and chilly
            saturation *= Mathf.Lerp(1f, 0.72f, snowOrBlizz);

            Color filterDawn = new Color(1.0f, 0.94f, 0.96f, 1f);
            Color filterDay = new Color(1.0f, 0.98f, 0.94f, 1f);
            Color filterDusk = Color.Lerp(new Color(1.0f, 0.92f, 0.91f, 1f), new Color(1.0f, 0.87f, 0.95f, 1f), duskSweep);
            Color filterNight = new Color(0.93f, 0.91f, 1.0f, 1f);
            Color targetFilter = Color.Lerp(
                Color.white,
                filterDawn * dawnW + filterDay * dayW + filterDusk * duskW + filterNight * nightW,
                effStrength);
            targetFilter.a = 1f;

            // --- B. SplitToning (THE signature 1986 GTA Vice City turquoise/violet shadows vs peach/coral/cyan highlights!) ---
            Color stShDawn = new Color(0.36f, 0.44f, 0.78f, 1f);     // Pastel twilight periwinkle-teal
            Color stShDay = new Color(0.22f, 0.72f, 0.82f, 1f);      // Iconic Miami Caribbean turquoise shadow bounce!
            Color stShDusk = new Color(0.42f, 0.14f, 0.68f, 1f);     // Deep synthwave orchid-violet shadow!
            Color stShNight = new Color(0.20f, 0.06f, 0.48f, 1f);    // Deep royal ultraviolet Ocean Drive shadow!

            Color stHiDawn = new Color(1.0f, 0.68f, 0.74f, 1f);      // Cotton-candy flamingo-pink highlight
            Color stHiDay = new Color(1.0f, 0.84f, 0.64f, 1f);       // Warm Miami golden-peach sunlight highlight
            Color stHiDusk = Color.Lerp(new Color(1.0f, 0.48f, 0.30f, 1f), new Color(1.0f, 0.38f, 0.68f, 1f), duskSweep);
            Color stHiNight = new Color(0.24f, 0.92f, 1.0f, 1f);     // Electric Vice City neon-cyan highlight!

            Color neutralGrey = new Color(0.5f, 0.5f, 0.5f, 1f);
            Color targetSplitShadow = Color.Lerp(neutralGrey, stShDawn * dawnW + stShDay * dayW + stShDusk * duskW + stShNight * nightW, effStrength);
            Color targetSplitHigh = Color.Lerp(neutralGrey, stHiDawn * dawnW + stHiDay * dayW + stHiDusk * duskW + stHiNight * nightW, effStrength);
            targetSplitShadow.a = 1f;
            targetSplitHigh.a = 1f;
            float targetSplitBalance = (dawnW * 10f + dayW * 12f + duskW * 16f + nightW * -10f) * effStrength;

            // --- C. WhiteBalance (Warm tropical Florida sun + signature 1986 Kodak magenta tint!) ---
            float wbTemp = (dawnW * 16f + dayW * 12f + duskW * 24f + nightW * -10f) * effStrength;
            wbTemp = Mathf.Lerp(wbTemp, -8f * effStrength, rainOrStorm * 0.55f + snowOrBlizz * 0.75f);
            float wbTint = (dawnW * 18f + dayW * 10f + duskW * 28f + nightW * 22f) * effStrength;

            // --- D. ShadowsMidtonesHighlights (Subtle pastel cyan/violet shadow lift + warm coral highlight bloom) ---
            Vector4 smhShadow = Vector4.Lerp(
                new Vector4(1f, 1f, 1f, 0f),
                new Vector4(
                    dawnW * 0.96f + dayW * 0.90f + duskW * 1.04f + nightW * 0.98f,
                    dawnW * 0.95f + dayW * 1.04f + duskW * 0.88f + nightW * 0.88f,
                    dawnW * 1.08f + dayW * 1.08f + duskW * 1.14f + nightW * 1.16f,
                    0.02f),
                effStrength * 0.72f);
            Vector4 smhMid = Vector4.Lerp(
                new Vector4(1f, 1f, 1f, 0f),
                new Vector4(
                    dawnW * 1.04f + dayW * 1.02f + duskW * 1.08f + nightW * 0.96f,
                    dawnW * 0.97f + dayW * 1.00f + duskW * 0.93f + nightW * 0.96f,
                    dawnW * 1.02f + dayW * 0.98f + duskW * 1.04f + nightW * 1.08f,
                    0f),
                effStrength * 0.65f);
            Vector4 smhHigh = Vector4.Lerp(
                new Vector4(1f, 1f, 1f, 0f),
                new Vector4(
                    dawnW * 1.06f + dayW * 1.04f + duskW * 1.10f + nightW * 0.95f,
                    dawnW * 0.97f + dayW * 1.00f + duskW * 0.92f + nightW * 1.06f,
                    dawnW * 1.00f + dayW * 0.94f + duskW * 0.98f + nightW * 1.12f,
                    0.02f),
                effStrength * 0.70f);

            // --- E. Bloom (Iconic GTA Vice City PS2 "Trails" dreamy soft halation + vivid neon night glow!) ---
            float bloomThreshold = Mathf.Lerp(0.90f, dawnW * 0.82f + dayW * 0.85f + duskW * 0.74f + nightW * 0.70f, effStrength);
            float bloomIntensity = Mathf.Lerp(0.40f, dawnW * 0.62f + dayW * 0.52f + duskW * 0.82f + nightW * 0.90f, effStrength);
            // Boost neon glow slightly in rainy streets so wet reflections sparkle!
            bloomIntensity += rainOrStorm * 0.14f * effStrength;
            float bloomScatter = Mathf.Lerp(0.70f, dawnW * 0.74f + dayW * 0.72f + duskW * 0.79f + nightW * 0.77f, effStrength);

            Color bloomTintDawn = new Color(1.0f, 0.78f, 0.86f, 1f);
            Color bloomTintDay = new Color(1.0f, 0.90f, 0.92f, 1f);
            Color bloomTintDusk = Color.Lerp(new Color(1.0f, 0.72f, 0.78f, 1f), new Color(1.0f, 0.58f, 0.88f, 1f), duskSweep);
            Color bloomTintNight = new Color(0.98f, 0.60f, 1.0f, 1f);
            Color targetBloomTint = Color.Lerp(
                Color.white,
                bloomTintDawn * dawnW + bloomTintDay * dayW + bloomTintDusk * duskW + bloomTintNight * nightW,
                effStrength);
            targetBloomTint.a = 1f;

            // --- F. Subtle 1986 Cinema Vignette, Chromatic Aberration & Film Grain ---
            Color vigColor = Color.Lerp(
                new Color(0.14f, 0.05f, 0.22f, 1f), // Rich Miami plum-violet vignette
                new Color(0.06f, 0.02f, 0.16f, 1f), // Deeper midnight ultraviolet vignette
                nightW);
            float vigIntensity = (dawnW * 0.17f + dayW * 0.14f + duskW * 0.23f + nightW * 0.26f) * effStrength;
            float caIntensity = (dawnW * 0.055f + dayW * 0.045f + duskW * 0.075f + nightW * 0.09f) * effStrength;
            float grainIntensity = (dawnW * 0.05f + dayW * 0.04f + duskW * 0.065f + nightW * 0.075f) * effStrength;

            // Apply to cached URP Volume components (smooth lerp in Play Mode, instant snap on scene load)
            float blend = immediate ? 1f : Mathf.Clamp01(Time.deltaTime * 3.5f);

            if (_volTonemapping != null)
            {
                _volTonemapping.active = true;
                _volTonemapping.mode.Override(TonemappingMode.ACES);
            }
            if (_volColorAdj != null)
            {
                _volColorAdj.active = true;
                _volColorAdj.postExposure.Override(Mathf.Lerp(_volColorAdj.postExposure.value, postExp, blend));
                _volColorAdj.contrast.Override(Mathf.Lerp(_volColorAdj.contrast.value, contrast, blend));
                _volColorAdj.saturation.Override(Mathf.Lerp(_volColorAdj.saturation.value, saturation, blend));
                _volColorAdj.colorFilter.Override(Color.Lerp(_volColorAdj.colorFilter.value, targetFilter, blend));
            }
            if (_volSplitToning != null)
            {
                _volSplitToning.active = true;
                _volSplitToning.shadows.Override(Color.Lerp(_volSplitToning.shadows.value, targetSplitShadow, blend));
                _volSplitToning.highlights.Override(Color.Lerp(_volSplitToning.highlights.value, targetSplitHigh, blend));
                _volSplitToning.balance.Override(Mathf.Lerp(_volSplitToning.balance.value, targetSplitBalance, blend));
            }
            if (_volWhiteBalance != null)
            {
                _volWhiteBalance.active = true;
                _volWhiteBalance.temperature.Override(Mathf.Lerp(_volWhiteBalance.temperature.value, wbTemp, blend));
                _volWhiteBalance.tint.Override(Mathf.Lerp(_volWhiteBalance.tint.value, wbTint, blend));
            }
            if (_volSMH != null)
            {
                _volSMH.active = true;
                _volSMH.shadows.Override(Vector4.Lerp(_volSMH.shadows.value, smhShadow, blend));
                _volSMH.midtones.Override(Vector4.Lerp(_volSMH.midtones.value, smhMid, blend));
                _volSMH.highlights.Override(Vector4.Lerp(_volSMH.highlights.value, smhHigh, blend));
            }
            if (_volBloom != null)
            {
                _volBloom.active = true;
                _volBloom.threshold.Override(Mathf.Lerp(_volBloom.threshold.value, bloomThreshold, blend));
                _volBloom.intensity.Override(Mathf.Lerp(_volBloom.intensity.value, bloomIntensity, blend));
                _volBloom.scatter.Override(Mathf.Lerp(_volBloom.scatter.value, bloomScatter, blend));
                _volBloom.tint.Override(Color.Lerp(_volBloom.tint.value, targetBloomTint, blend));
            }
            if (_volVignette != null)
            {
                _volVignette.active = true;
                _volVignette.color.Override(Color.Lerp(_volVignette.color.value, vigColor, blend));
                _volVignette.intensity.Override(Mathf.Lerp(_volVignette.intensity.value, vigIntensity, blend));
                _volVignette.smoothness.Override(0.46f);
            }
            if (_volChromaticAberration != null)
            {
                _volChromaticAberration.active = true;
                _volChromaticAberration.intensity.Override(Mathf.Lerp(_volChromaticAberration.intensity.value, caIntensity, blend));
            }
            if (_volFilmGrain != null)
            {
                _volFilmGrain.active = true;
                _volFilmGrain.type.Override(FilmGrainLookup.Thin1);
                _volFilmGrain.intensity.Override(Mathf.Lerp(_volFilmGrain.intensity.value, grainIntensity, blend));
                _volFilmGrain.response.Override(0.75f);
            }

            // --- G. Push Global Vice City Shader Uniforms for Buildings, Roads, Ground Mist & Foliage ---
            Color shaderShadowTint =
                new Color(0.36f, 0.36f, 0.60f, 1f) * dawnW +
                new Color(0.24f, 0.56f, 0.68f, 1f) * dayW +
                new Color(0.40f, 0.16f, 0.54f, 1f) * duskW +
                new Color(0.18f, 0.08f, 0.38f, 1f) * nightW;
            shaderShadowTint.a = 1f;

            Color shaderHighlightTint =
                new Color(1.0f, 0.78f, 0.78f, 1f) * dawnW +
                new Color(1.0f, 0.94f, 0.82f, 1f) * dayW +
                Color.Lerp(new Color(1.0f, 0.58f, 0.42f, 1f), new Color(1.0f, 0.42f, 0.74f, 1f), duskSweep) * duskW +
                new Color(0.38f, 0.88f, 1.0f, 1f) * nightW;
            shaderHighlightTint.a = 1f;

            Color shaderRimColor =
                new Color(1.0f, 0.62f, 0.76f, 1f) * dawnW * 0.24f +
                new Color(0.42f, 0.94f, 1.0f, 1f) * dayW * 0.14f +
                Color.Lerp(new Color(1.0f, 0.48f, 0.38f, 1f), new Color(1.0f, 0.26f, 0.72f, 1f), duskSweep) * duskW * 0.42f +
                new Color(1.0f, 0.24f, 0.82f, 1f) * nightW * 0.36f;
            shaderRimColor.a = 1f;

            Shader.SetGlobalFloat(PropViceCityStrength, effStrength);
            Shader.SetGlobalColor(PropViceCityShadowTint, shaderShadowTint);
            Shader.SetGlobalColor(PropViceCityHighlightTint, shaderHighlightTint);
            Shader.SetGlobalColor(PropViceCityRimColor, shaderRimColor);
            Shader.SetGlobalFloat(PropViceCityNightFactor, Mathf.Clamp01(nightW + duskW * 0.45f));
        }

        public void SetupGroundMist()
        {
            if (!enableGroundMist)
            {
                if (_groundMistObject != null)
                {
                    if (Application.isPlaying) Destroy(_groundMistObject);
                    else DestroyImmediate(_groundMistObject);
                    _groundMistObject = null;
                }
                return;
            }

            if (_groundMistObject == null)
            {
                _groundMistObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _groundMistObject.name = "ProceduralGroundMistPlane";
                _groundMistObject.transform.SetParent(transform);

                // Remove collider so it never interferes with player movement or raycasts
                Collider col = _groundMistObject.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                // Rotate 90 deg around X to lay flat horizontally on ground, facing up towards top-down camera
                _groundMistObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                _groundMistObject.transform.localScale = new Vector3(groundMistSize, groundMistSize, 1f);

                if (groundMistMaterial == null)
                {
                    Shader s = Shader.Find("Custom/ProceduralGroundMist");
                    if (s != null) groundMistMaterial = new Material(s);
                }

                if (groundMistMaterial != null)
                {
                    _instancedGroundMistMaterial = new Material(groundMistMaterial);
                    _instancedGroundMistMaterial.SetColor("_MistColor", dayGroundMistColor);
                    var rend = _groundMistObject.GetComponent<MeshRenderer>();
                    rend.sharedMaterial = _instancedGroundMistMaterial;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
            }
        }

        public void SetupDustMotes()
        {
            if (!enableDustMotes)
            {
                if (_dustParticleSystem != null)
                {
                    if (Application.isPlaying) Destroy(_dustParticleSystem.gameObject);
                    else DestroyImmediate(_dustParticleSystem.gameObject);
                    _dustParticleSystem = null;
                }
                return;
            }

            if (_dustParticleSystem == null)
            {
                GameObject dustObj = new GameObject("AtmosphericDustMotes");
                dustObj.transform.SetParent(transform);
                _dustParticleSystem = dustObj.AddComponent<ParticleSystem>();

                var renderer = dustObj.GetComponent<ParticleSystemRenderer>();
                if (dustMoteMaterial == null)
                {
                    Shader s = Shader.Find("Custom/AtmosphericDustMote");
                    if (s != null) dustMoteMaterial = new Material(s);
                }
                if (dustMoteMaterial != null)
                {
                    _instancedDustMaterial = new Material(dustMoteMaterial);
                    _instancedDustMaterial.SetColor("_TintColor", new Color(1.0f, 0.96f, 0.88f, 0.88f));
                    renderer.sharedMaterial = _instancedDustMaterial;
                }
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            Vector2 dir = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : new Vector2(0.95f, 0.31f);

            var ps = _dustParticleSystem;
            var main = ps.main;
            main.loop = true;
            main.maxParticles = dustMoteCount + 48; // Reserve headroom for movement dust bursts
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(dustMoteSize * 0.38f, dustMoteSize * 1.65f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = dayDustColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = ps.emission;
            emission.rateOverTime = dustMoteCount / 6.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 4.2f, 20f);
            shape.position = new Vector3(0f, 1.2f, 0f);
            _dustBoxInInteriorMode = false;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(dir.x * 0.18f, dir.x * 0.68f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.07f, 0.11f);
            velocity.z = new ParticleSystem.MinMaxCurve(dir.y * 0.18f, dir.y * 0.68f);

            var rotLife = ps.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.separateAxes = false;
            rotLife.z = new ParticleSystem.MinMaxCurve(-0.75f, 0.75f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = false;
            noise.strength = 0.48f;
            noise.frequency = 0.52f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var colorLife = ps.colorOverLifetime;
            colorLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(1f, 0.78f), new GradientAlphaKey(0f, 1f) }
            );
            colorLife.color = grad;

            if (!ps.isPlaying) ps.Play();
        }

        public void SetupDustPuffs()
        {
            if (!enableDustPuffs)
            {
                if (_dustPuffParticleSystem != null)
                {
                    if (Application.isPlaying) Destroy(_dustPuffParticleSystem.gameObject);
                    else DestroyImmediate(_dustPuffParticleSystem.gameObject);
                    _dustPuffParticleSystem = null;
                }
                return;
            }

            if (_dustPuffTexture == null)
            {
                _dustPuffTexture = CreateProceduralDustPuffTexture();
            }

            if (_dustPuffMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s == null) s = Shader.Find("Sprites/Default");
                if (s != null)
                {
                    _dustPuffMaterial = new Material(s);
                    _dustPuffMaterial.name = "RuntimeDustPuffMat";
                    if (_dustPuffMaterial.HasProperty("_BaseMap"))
                        _dustPuffMaterial.SetTexture("_BaseMap", _dustPuffTexture);
                    if (_dustPuffMaterial.HasProperty("_MainTex"))
                        _dustPuffMaterial.SetTexture("_MainTex", _dustPuffTexture);
                    if (_dustPuffMaterial.HasProperty("_Surface"))
                        _dustPuffMaterial.SetFloat("_Surface", 1f);
                    if (_dustPuffMaterial.HasProperty("_Blend"))
                        _dustPuffMaterial.SetFloat("_Blend", 0f);
                    if (_dustPuffMaterial.HasProperty("_SrcBlend"))
                        _dustPuffMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (_dustPuffMaterial.HasProperty("_DstBlend"))
                        _dustPuffMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    if (_dustPuffMaterial.HasProperty("_ZWrite"))
                        _dustPuffMaterial.SetFloat("_ZWrite", 0f);
                    if (_dustPuffMaterial.HasProperty("_Cull"))
                        _dustPuffMaterial.SetFloat("_Cull", (float)CullMode.Off);
                    _dustPuffMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _dustPuffMaterial.renderQueue = (int)RenderQueue.Transparent + 120;
                }
            }

            if (_dustPuffParticleSystem == null)
            {
                GameObject puffObj = new GameObject("AtmosphericDustPuffs");
                puffObj.transform.SetParent(transform);
                _dustPuffParticleSystem = puffObj.AddComponent<ParticleSystem>();

                var renderer = puffObj.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = _dustPuffMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            Vector2 dir = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : new Vector2(0.95f, 0.31f);

            var ps = _dustPuffParticleSystem;
            var main = ps.main;
            main.loop = true;
            main.maxParticles = dustPuffCount + 12;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(dustPuffSize * 0.65f, dustPuffSize * 1.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new Color(0.92f, 0.86f, 0.72f, 0.11f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = ps.emission;
            emission.rateOverTime = dustPuffCount / 6.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 2.2f, 18f);
            shape.position = new Vector3(0f, 0.7f, 0f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(dir.x * 0.35f, dir.x * 0.85f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            velocity.z = new ParticleSystem.MinMaxCurve(dir.y * 0.35f, dir.y * 0.85f);

            var rotLife = ps.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.separateAxes = false;
            rotLife.z = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve expandCurve = new AnimationCurve(
                new Keyframe(0f, 0.65f),
                new Keyframe(0.5f, 1.05f),
                new Keyframe(1f, 1.40f)
            );
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, expandCurve);

            var colorLife = ps.colorOverLifetime;
            colorLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.85f, 0.70f), new GradientAlphaKey(0f, 1f) }
            );
            colorLife.color = grad;

            if (!ps.isPlaying) ps.Play();
        }

        private static Texture2D CreateProceduralDustPuffTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "ProceduralDustPuffTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // Soft cloudy wisp silhouette (multi-lobe organic puff)
                    float lobe = 0.84f + Mathf.Sin(ang * 3f + 0.6f) * 0.08f + Mathf.Cos(ang * 5f - 1.1f) * 0.05f;
                    float radial = Mathf.Clamp01(1f - r / lobe);
                    float soft = radial * radial * (3f - 2f * radial);
                    float noise = 0.80f + 0.20f * Mathf.Sin(nx * 6.5f + ny * 4.2f) * Mathf.Cos(ny * 5.8f - nx * 3.1f);
                    float alpha = Mathf.Clamp01(soft * noise);

                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// Emits a localized burst of swirling dust specks & soft dust puffs (e.g. sprint/dash kick-up).
        /// </summary>
        public void EmitDustBurst(Vector3 worldPos, int speckCount = 12, int puffCount = 2)
        {
            if (_dustWeatherVisibility < 0.25f) return;

            if (_dustParticleSystem != null && _dustParticleSystem.gameObject.activeInHierarchy && speckCount > 0)
            {
                var emitParams = new ParticleSystem.EmitParams();
                for (int i = 0; i < speckCount; i++)
                {
                    Vector2 rnd = Random.insideUnitCircle * 0.55f;
                    emitParams.position = new Vector3(worldPos.x + rnd.x, worldPos.y + Random.Range(0.15f, 0.85f), worldPos.z + rnd.y);
                    emitParams.velocity = new Vector3(rnd.x * 1.4f, Random.Range(0.45f, 1.25f), rnd.y * 1.4f);
                    emitParams.startLifetime = Random.Range(1.8f, 3.6f);
                    emitParams.startSize = Random.Range(dustMoteSize * 0.55f, dustMoteSize * 1.75f);
                    _dustParticleSystem.Emit(emitParams, 1);
                }
            }

            if (_dustPuffParticleSystem != null && _dustPuffParticleSystem.gameObject.activeInHierarchy && puffCount > 0)
            {
                var puffParams = new ParticleSystem.EmitParams();
                for (int i = 0; i < puffCount; i++)
                {
                    Vector2 rnd = Random.insideUnitCircle * 0.35f;
                    puffParams.position = new Vector3(worldPos.x + rnd.x, worldPos.y + 0.35f, worldPos.z + rnd.y);
                    puffParams.velocity = new Vector3(rnd.x * 0.6f, Random.Range(0.15f, 0.45f), rnd.y * 0.6f);
                    puffParams.startLifetime = Random.Range(1.6f, 2.8f);
                    puffParams.startSize = Random.Range(0.95f, 1.55f);
                    _dustPuffParticleSystem.Emit(puffParams, 1);
                }
            }
        }

        private void UpdateMovementDustKickup()
        {
            _movementDustCheckTimer -= Time.deltaTime;
            if (_movementDustCheckTimer > 0f) return;
            _movementDustCheckTimer = 0.28f;

            if (_dustWeatherVisibility < 0.25f) return;
            if (RuinEnvironmentDresser.IsCurrentStageInhabitedSurvivorCamp()) return;

            var players = PlayerRegistry.AllPlayers;
            if (players == null || players.Count == 0) return;

            for (int i = 0; i < players.Count; i++)
            {
                PlayerController p = players[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                if (!PlayerRegistry.IsPlayerInCurrentArea(p)) continue;

                int id = p.GetInstanceID();
                Vector3 curPos = p.transform.position;
                if (_trackedPlayerPositions.TryGetValue(id, out Vector3 prevPos))
                {
                    float distSq = (curPos - prevPos).sqrMagnitude;
                    // Ignore teleports/warps (> 9m in 0.28s) and trigger on sprint/dash (> 1.55m in 0.28s => ~5.5 m/s)
                    if (distSq > 2.4f && distSq < 81f)
                    {
                        bool isFastDash = distSq > 9.0f;
                        EmitDustBurst(curPos, isFastDash ? 14 : 6, isFastDash ? 2 : 1);
                    }
                }
                _trackedPlayerPositions[id] = curPos;
            }
        }

        public void SetupWindDebris()
        {
            if (!enableWindDebris)
            {
                if (_windDebrisParticleSystem != null)
                {
                    if (Application.isPlaying) Destroy(_windDebrisParticleSystem.gameObject);
                    else DestroyImmediate(_windDebrisParticleSystem.gameObject);
                    _windDebrisParticleSystem = null;
                }
                return;
            }

            if (_windDebrisAtlas == null)
            {
                _windDebrisAtlas = CreateProceduralDebrisAtlas();
            }

            if (_windDebrisMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (s == null) s = Shader.Find("Sprites/Default");
                if (s != null)
                {
                    _windDebrisMaterial = new Material(s);
                    _windDebrisMaterial.name = "RuntimeWindDebrisMat";
                    if (_windDebrisMaterial.HasProperty("_BaseMap"))
                        _windDebrisMaterial.SetTexture("_BaseMap", _windDebrisAtlas);
                    if (_windDebrisMaterial.HasProperty("_MainTex"))
                        _windDebrisMaterial.SetTexture("_MainTex", _windDebrisAtlas);
                    if (_windDebrisMaterial.HasProperty("_Surface"))
                        _windDebrisMaterial.SetFloat("_Surface", 1f);
                    if (_windDebrisMaterial.HasProperty("_Blend"))
                        _windDebrisMaterial.SetFloat("_Blend", 0f);
                    if (_windDebrisMaterial.HasProperty("_SrcBlend"))
                        _windDebrisMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (_windDebrisMaterial.HasProperty("_DstBlend"))
                        _windDebrisMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    if (_windDebrisMaterial.HasProperty("_ZWrite"))
                        _windDebrisMaterial.SetFloat("_ZWrite", 0f);
                    if (_windDebrisMaterial.HasProperty("_Cull"))
                        _windDebrisMaterial.SetFloat("_Cull", (float)CullMode.Off);
                    _windDebrisMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _windDebrisMaterial.renderQueue = (int)RenderQueue.Transparent + 140;
                }
            }

            if (_windDebrisParticleSystem == null)
            {
                GameObject debrisObj = new GameObject("AtmosphericWindDebris");
                debrisObj.transform.SetParent(transform);
                _windDebrisParticleSystem = debrisObj.AddComponent<ParticleSystem>();

                var renderer = debrisObj.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = _windDebrisMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            Vector2 dir = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : new Vector2(0.95f, 0.31f);

            var ps = _windDebrisParticleSystem;
            var main = ps.main;
            main.loop = true;
            main.maxParticles = windDebrisCount;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(windDebrisSize * 0.65f, windDebrisSize * 1.45f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new Color(0.76f, 0.70f, 0.58f, 0.72f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = ps.emission;
            emission.rateOverTime = windDebrisCount / 5.8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 3.6f, 20f);
            shape.position = new Vector3(0f, 1.1f, 0f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(dir.x * 1.55f, dir.x * 3.15f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.18f, 0.14f);
            velocity.z = new ParticleSystem.MinMaxCurve(dir.y * 1.55f, dir.y * 3.15f);

            var rotLife = ps.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.separateAxes = true;
            rotLife.x = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
            rotLife.y = new ParticleSystem.MinMaxCurve(-2.0f, 2.0f);
            rotLife.z = new ParticleSystem.MinMaxCurve(-3.0f, 3.0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = false;
            noise.strength = 0.42f;
            noise.frequency = 0.45f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var texSheet = ps.textureSheetAnimation;
            texSheet.enabled = true;
            texSheet.mode = ParticleSystemAnimationMode.Grid;
            texSheet.numTilesX = 2;
            texSheet.numTilesY = 2;
            texSheet.animation = ParticleSystemAnimationType.WholeSheet;
            texSheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            texSheet.cycleCount = 0;

            var colorLife = ps.colorOverLifetime;
            colorLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.80f), new GradientAlphaKey(0f, 1f) }
            );
            colorLife.color = grad;

            if (!ps.isPlaying) ps.Play();
        }

        /// <summary>
        /// Generates a tiny 64x64 2x2 sprite atlas (dry leaf, torn paper scrap, ash flake, twig sliver)
        /// with zero external asset dependency.
        /// </summary>
        private static Texture2D CreateProceduralDebrisAtlas()
        {
            const int size = 64;
            const int half = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "ProceduralWindDebrisAtlas";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int tileY = y / half;
                float ly = ((y % half) + 0.5f) / half * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    int tileX = x / half;
                    float lx = ((x % half) + 0.5f) / half * 2f - 1f;

                    float alpha = 0f;
                    float shade = 1f;

                    if (tileX == 0 && tileY == 1)
                    {
                        // Tile 0: Dry leaf (almond silhouette rotated slightly)
                        float rx = lx * 0.82f + ly * 0.57f;
                        float ry = -lx * 0.57f + ly * 0.82f;
                        float width = (1f - rx * rx * 1.35f) * 0.42f;
                        if (Mathf.Abs(rx) < 0.82f && width > 0f)
                        {
                            float edge = 1f - Mathf.Abs(ry) / Mathf.Max(0.01f, width);
                            alpha = Mathf.Clamp01(edge * 4.5f);
                            shade = 0.82f + 0.18f * Mathf.Clamp01(1f - Mathf.Abs(ry) * 3f);
                        }
                    }
                    else if (tileX == 1 && tileY == 1)
                    {
                        // Tile 1: Torn paper scrap (skewed jagged rectangle)
                        float rx = lx * 0.92f - ly * 0.38f;
                        float ry = lx * 0.38f + ly * 0.92f;
                        float jag = Mathf.Sin(rx * 11f) * 0.06f + Mathf.Cos(ry * 9f) * 0.05f;
                        float dx = 0.62f + jag - Mathf.Abs(rx);
                        float dy = 0.42f - jag - Mathf.Abs(ry);
                        float d = Mathf.Min(dx, dy);
                        alpha = Mathf.Clamp01(d * 9f);
                        shade = 0.92f + 0.08f * rx;
                    }
                    else if (tileX == 0 && tileY == 0)
                    {
                        // Tile 2: Irregular ash flake
                        float r = Mathf.Sqrt(lx * lx + ly * ly);
                        float ang = Mathf.Atan2(ly, lx);
                        float rad = 0.56f + Mathf.Sin(ang * 3f + 0.7f) * 0.12f + Mathf.Cos(ang * 5f) * 0.07f;
                        alpha = Mathf.Clamp01((rad - r) * 6.5f);
                        shade = 0.78f + 0.22f * Mathf.Clamp01(1f - r);
                    }
                    else
                    {
                        // Tile 3: Tiny windblown twig / grit sliver
                        float rx = lx * 0.76f + ly * 0.65f;
                        float ry = -lx * 0.65f + ly * 0.76f;
                        float dx = 0.74f - Mathf.Abs(rx);
                        float dy = 0.16f + Mathf.Sin(rx * 6f) * 0.04f - Mathf.Abs(ry);
                        alpha = Mathf.Clamp01(Mathf.Min(dx, dy) * 10f);
                        shade = 0.76f;
                    }

                    byte c = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private void StopAndHideAllDustSystems()
        {
            if (_dustParticleSystem != null)
            {
                if (_dustParticleSystem.isPlaying) _dustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_dustParticleSystem.gameObject.activeSelf) _dustParticleSystem.gameObject.SetActive(false);
            }
            if (_dustPuffParticleSystem != null)
            {
                if (_dustPuffParticleSystem.isPlaying) _dustPuffParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_dustPuffParticleSystem.gameObject.activeSelf) _dustPuffParticleSystem.gameObject.SetActive(false);
            }
            if (_windDebrisParticleSystem != null)
            {
                if (_windDebrisParticleSystem.isPlaying) _windDebrisParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_windDebrisParticleSystem.gameObject.activeSelf) _windDebrisParticleSystem.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Deterministic random ON/OFF wind dust window driven by synced DayNightManager time
        /// so Host and Client experience dust wind gusts turning ON/OFF in sync with zero network packets.
        /// </summary>
        private bool IsRandomDustWindowActive(DayNightManager dn)
        {
            if (!enableRandomDustCycle) return true;

            float windowSec = Mathf.Max(8f, randomDustWindowSeconds);
            int bucket;
            if (dn != null)
            {
                // Synced day + game hour mapped into deterministic windows (~26 real seconds each)
                double totalHours = dn.DayCount * 24.0 + dn.GetGameHour24();
                bucket = Mathf.FloorToInt((float)(totalHours * (3600.0 / (windowSec * 12.0))));
            }
            else
            {
                bucket = Mathf.FloorToInt(Time.time / windowSec);
            }

            // Deterministic stage offset so different stages vary naturally while staying synced across Co-op
            int stageSalt = 0;
            if (WorldMapManager.Instance != null && WorldMapManager.Instance.IsWorldInitialized)
            {
                stageSalt = WorldMapManager.Instance.CurrentPlayerX * 73856093 ^ WorldMapManager.Instance.CurrentPlayerY * 19349663;
            }

            unchecked
            {
                uint h = (uint)(bucket * 374761393 + stageSalt * 668265263 + 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= (h >> 16);
                float roll = (h & 0xFFFFu) / 65535f;
                return roll <= randomDustOnChance;
            }
        }

        private void SyncWithDayNightCycle()
        {
            var dn = DayNightManager.Instance;
            bool nvgActive = NightCombatItemManager.Instance != null && NightCombatItemManager.Instance.IsNvgActive;
            bool isInhabitedCamp = RuinEnvironmentDresser.IsCurrentStageInhabitedSurvivorCamp();
            bool isNight = dn != null && (dn.IsNight || dn.CurrentDarknessAlpha > 0.005f);
            bool isCampNight = isInhabitedCamp && isNight;

            // Check Rain / Snow weather (Weather stays untouched; ONLY dust is completely turned OFF during Rain/Snow!)
            bool isRainOrSnow = WeatherManager.Instance != null &&
                                (WeatherManager.Instance.IsRaining ||
                                 WeatherManager.Instance.IsSnowing ||
                                 WeatherManager.Instance.RainIntensity > 0.01f ||
                                 WeatherManager.Instance.SnowParticleIntensity > 0.01f);

            // Smooth random ON/OFF dust wind cycle (synced deterministically across Co-op)
            bool dustAllowedNow = dustMasterEnabled && !isRainOrSnow && IsRandomDustWindowActive(dn);
            _randomDustCycleAlpha = Mathf.MoveTowards(_randomDustCycleAlpha, dustAllowedNow ? 1f : 0f, Time.deltaTime * (isRainOrSnow ? 6f : 0.65f));
            _dustWeatherVisibility = isRainOrSnow ? 0f : _randomDustCycleAlpha;

            bool isInsideInterior = BuildingInteriorManager.IsInsideInterior;

            // Keep building interiors clean of exterior ground mist & outdoor windblown debris
            if (isInsideInterior)
            {
                if (RenderSettings.fog) RenderSettings.fog = false;
                if (_groundMistObject != null && _groundMistObject.activeSelf) _groundMistObject.SetActive(false);
                if (_windDebrisParticleSystem != null && _windDebrisParticleSystem.gameObject.activeSelf) _windDebrisParticleSystem.gameObject.SetActive(false);

                if (!dustMasterEnabled || isInhabitedCamp)
                {
                    StopAndHideAllDustSystems();
                    return;
                }

                bool showInteriorDust = enableDustMotes && _randomDustCycleAlpha > 0.01f;
                if (_dustParticleSystem != null)
                {
                    if (_dustParticleSystem.gameObject.activeSelf != showInteriorDust)
                        _dustParticleSystem.gameObject.SetActive(showInteriorDust);
                    if (showInteriorDust && !_dustBoxInInteriorMode)
                    {
                        var shape = _dustParticleSystem.shape;
                        shape.scale = new Vector3(13f, 3.0f, 11f);
                        _dustBoxInInteriorMode = true;
                    }
                    if (showInteriorDust && dn != null)
                    {
                        if (!_dustParticleSystem.isPlaying) _dustParticleSystem.Play();
                        Color indoorDust = isNight
                            ? new Color(0.56f, 0.76f, 1.0f, 0.44f)
                            : (dn.IsDusk
                                ? new Color(1.0f, 0.58f, 0.76f, 0.56f)
                                : new Color(1.0f, 0.90f, 0.84f, 0.54f));
                        var main = _dustParticleSystem.main;
                        main.startColor = Color.Lerp(main.startColor.color, indoorDust, Time.deltaTime * 3f);
                        var em = _dustParticleSystem.emission;
                        em.rateOverTime = (dustMoteCount / 6.2f) * 0.75f * _randomDustCycleAlpha;
                    }
                }

                bool showInteriorPuffs = enableDustPuffs && !nvgActive && _randomDustCycleAlpha > 0.01f;
                if (_dustPuffParticleSystem != null)
                {
                    if (_dustPuffParticleSystem.gameObject.activeSelf != showInteriorPuffs)
                        _dustPuffParticleSystem.gameObject.SetActive(showInteriorPuffs);
                    if (showInteriorPuffs && dn != null)
                    {
                        if (!_dustPuffParticleSystem.isPlaying) _dustPuffParticleSystem.Play();
                        var puffShape = _dustPuffParticleSystem.shape;
                        puffShape.scale = new Vector3(11f, 1.8f, 9f);
                        Color indoorPuff = isNight
                            ? new Color(0.42f, 0.32f, 0.68f, 0.04f)
                            : (dn.IsDusk
                                ? new Color(0.98f, 0.56f, 0.70f, 0.085f)
                                : new Color(0.96f, 0.86f, 0.84f, 0.075f));
                        var main = _dustPuffParticleSystem.main;
                        main.startColor = Color.Lerp(main.startColor.color, indoorPuff, Time.deltaTime * 3f);
                        var em = _dustPuffParticleSystem.emission;
                        em.rateOverTime = (dustPuffCount / 6.5f) * 0.60f * _randomDustCycleAlpha;
                    }
                }

                return;
            }

            if (_dustBoxInInteriorMode)
            {
                if (_dustParticleSystem != null)
                {
                    var shape = _dustParticleSystem.shape;
                    shape.scale = new Vector3(26f, 4.2f, 20f);
                }
                if (_dustPuffParticleSystem != null)
                {
                    var puffShape = _dustPuffParticleSystem.shape;
                    puffShape.scale = new Vector3(24f, 2.2f, 18f);
                }
                _dustBoxInInteriorMode = false;
            }

            // Suppress ground mist & distance fog during NVG or in inhabited Survivor Camp at night
            bool suppressMistAndFog = nvgActive || isCampNight;
            if (suppressMistAndFog)
            {
                if (RenderSettings.fog) RenderSettings.fog = false;
                if (_groundMistObject != null && _groundMistObject.activeSelf) _groundMistObject.SetActive(false);
            }
            else if (_groundMistObject != null && !_groundMistObject.activeSelf && enableGroundMist)
            {
                _groundMistObject.SetActive(true);
            }

            // During Rain or Snow (or when Dust is disabled), completely turn OFF & clear all outdoor dust particles
            bool showOutdoorDust = dustMasterEnabled && !isRainOrSnow && _dustWeatherVisibility > 0.01f;
            if (!showOutdoorDust)
            {
                StopAndHideAllDustSystems();
            }
            else
            {
                if (_dustParticleSystem != null && enableDustMotes)
                {
                    if (!_dustParticleSystem.gameObject.activeSelf) _dustParticleSystem.gameObject.SetActive(true);
                    if (!_dustParticleSystem.isPlaying) _dustParticleSystem.Play();
                }
                if (_dustPuffParticleSystem != null)
                {
                    bool shouldShowPuffs = enableDustPuffs && !suppressMistAndFog;
                    if (_dustPuffParticleSystem.gameObject.activeSelf != shouldShowPuffs)
                        _dustPuffParticleSystem.gameObject.SetActive(shouldShowPuffs);
                    if (shouldShowPuffs && !_dustPuffParticleSystem.isPlaying) _dustPuffParticleSystem.Play();
                }
                if (_windDebrisParticleSystem != null && enableWindDebris)
                {
                    if (!_windDebrisParticleSystem.gameObject.activeSelf) _windDebrisParticleSystem.gameObject.SetActive(true);
                    if (!_windDebrisParticleSystem.isPlaying) _windDebrisParticleSystem.Play();
                }
            }

            if (dn == null) return;

            Color targetFog = (dn.CurrentPhase == DayNightManager.TimePhase.Night) ? nightFogColor :
                              (dn.CurrentPhase == DayNightManager.TimePhase.Dusk) ? duskFogColor : goldenFogColor;
            Color targetDust = (dn.CurrentPhase == DayNightManager.TimePhase.Night) ? nightDustColor :
                               (dn.CurrentPhase == DayNightManager.TimePhase.Dusk) ? duskDustColor : dayDustColor;
            Color targetMist = (dn.CurrentPhase == DayNightManager.TimePhase.Night) ? nightGroundMistColor :
                               (dn.CurrentPhase == DayNightManager.TimePhase.Dusk) ? duskGroundMistColor : dayGroundMistColor;
            Color targetDebris = (dn.CurrentPhase == DayNightManager.TimePhase.Night)
                ? new Color(0.36f, 0.34f, 0.64f, 0.44f)
                : (dn.CurrentPhase == DayNightManager.TimePhase.Dusk)
                    ? new Color(0.96f, 0.48f, 0.62f, 0.72f)
                    : new Color(0.90f, 0.78f, 0.72f, 0.68f);

            // Subtle biome tinting harmonized with Vice City tropical coastal palette
            if (isInhabitedCamp)
            {
                targetDust = isNight
                    ? new Color(1.0f, 0.64f, 0.86f, 0.36f) // Warm neon-campfire floating motes
                    : new Color(1.0f, 0.88f, 0.82f, 0.32f);
                targetDebris.a *= 0.35f;
            }
            else if (WorldMapManager.Instance != null &&
                     WorldMapManager.Instance.MapGenerator != null &&
                     WorldMapManager.Instance.IsWorldInitialized)
            {
                StageData stage = WorldMapManager.Instance.MapGenerator.GetStage(
                    WorldMapManager.Instance.CurrentPlayerX,
                    WorldMapManager.Instance.CurrentPlayerY);
                if (stage != null)
                {
                    switch (stage.biome)
                    {
                        case BiomeType.OvergrownForests:
                        case BiomeType.Waterways:
                            targetDust = Color.Lerp(targetDust, new Color(0.56f, 0.96f, 0.88f, targetDust.a), 0.32f);
                            targetDebris = Color.Lerp(targetDebris, new Color(0.46f, 0.78f, 0.66f, targetDebris.a), 0.38f);
                            break;
                        case BiomeType.UrbanRuins:
                        case BiomeType.Highways:
                            targetDust = Color.Lerp(targetDust, new Color(1.0f, 0.72f, 0.84f, targetDust.a), 0.28f);
                            targetDebris = Color.Lerp(targetDebris, new Color(0.88f, 0.68f, 0.76f, targetDebris.a), 0.28f);
                            break;
                    }
                }
            }

            if (!suppressMistAndFog)
            {
                if (enableFog)
                {
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.Linear;
                    RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFog, Time.deltaTime * 2f);
                    RenderSettings.fogStartDistance = Mathf.MoveTowards(RenderSettings.fogStartDistance, fogStartDistance, Time.deltaTime * 6f);
                    RenderSettings.fogEndDistance = Mathf.MoveTowards(RenderSettings.fogEndDistance, fogEndDistance, Time.deltaTime * 12f);
                }
                else
                {
                    RenderSettings.fog = false;
                }

                // Sync dynamic ground mist color (dim slightly when raining/snowing so rain/snow stays crisp)
                if (_instancedGroundMistMaterial != null)
                {
                    targetMist.a *= isRainOrSnow ? 0.40f : 1.0f;
                    Color cur = _instancedGroundMistMaterial.GetColor("_MistColor");
                    _instancedGroundMistMaterial.SetColor("_MistColor", Color.Lerp(cur, targetMist, Time.deltaTime * 2f));
                }
            }

            if (!showOutdoorDust) return;

            // Gentle organic wind gust wave (zero-GC)
            float gust = 1f + (Mathf.Sin(Time.time * 0.37f) * 0.28f + Mathf.Sin(Time.time * 0.89f) * 0.14f) * windGustStrength;
            float campRateScale = isInhabitedCamp ? 0.45f : 1.0f;

            // Sync dust motes color & random-cycle emission
            if (_dustParticleSystem != null && _dustParticleSystem.gameObject.activeSelf)
            {
                var main = _dustParticleSystem.main;
                main.startColor = Color.Lerp(main.startColor.color, targetDust, Time.deltaTime * 2f);
                var em = _dustParticleSystem.emission;
                em.rateOverTime = (dustMoteCount / 6.2f) * _dustWeatherVisibility * (isInhabitedCamp ? 0.35f : 1f);
            }

            // Sync soft billowing dust puffs
            if (_dustPuffParticleSystem != null && _dustPuffParticleSystem.gameObject.activeSelf)
            {
                Color targetPuff = (dn.CurrentPhase == DayNightManager.TimePhase.Night)
                    ? new Color(0.38f, 0.28f, 0.74f, 0.065f)
                    : (dn.CurrentPhase == DayNightManager.TimePhase.Dusk)
                        ? new Color(1.0f, 0.46f, 0.68f, 0.12f)
                        : new Color(1.0f, 0.86f, 0.82f, 0.10f);
                if (isInhabitedCamp) targetPuff.a *= 0.35f;
                var main = _dustPuffParticleSystem.main;
                main.startColor = Color.Lerp(main.startColor.color, targetPuff, Time.deltaTime * 2f);
                var em = _dustPuffParticleSystem.emission;
                em.rateOverTime = (dustPuffCount / 6.5f) * gust * campRateScale * _dustWeatherVisibility;
            }

            // Sync windblown debris color & gust emission
            if (_windDebrisParticleSystem != null && _windDebrisParticleSystem.gameObject.activeSelf)
            {
                var main = _windDebrisParticleSystem.main;
                main.startColor = Color.Lerp(main.startColor.color, targetDebris, Time.deltaTime * 2f);
                var em = _windDebrisParticleSystem.emission;
                em.rateOverTime = (windDebrisCount / 5.8f) * gust * campRateScale * _dustWeatherVisibility;
            }
        }

        private void OnDisable()
        {
            DestroyLegacyGodRayContainers();
            _trackedPlayerPositions.Clear();
            ResetGlobalViceCityShaders();

            if (_groundMistObject != null)
            {
                if (Application.isPlaying) Destroy(_groundMistObject);
                else DestroyImmediate(_groundMistObject);
                _groundMistObject = null;
            }

            if (_dustParticleSystem != null)
            {
                if (Application.isPlaying) Destroy(_dustParticleSystem.gameObject);
                else DestroyImmediate(_dustParticleSystem.gameObject);
                _dustParticleSystem = null;
            }

            if (_dustPuffParticleSystem != null)
            {
                if (Application.isPlaying) Destroy(_dustPuffParticleSystem.gameObject);
                else DestroyImmediate(_dustPuffParticleSystem.gameObject);
                _dustPuffParticleSystem = null;
            }

            if (_windDebrisParticleSystem != null)
            {
                if (Application.isPlaying) Destroy(_windDebrisParticleSystem.gameObject);
                else DestroyImmediate(_windDebrisParticleSystem.gameObject);
                _windDebrisParticleSystem = null;
            }

            if (_instancedGroundMistMaterial != null)
            {
                if (Application.isPlaying) Destroy(_instancedGroundMistMaterial);
                else DestroyImmediate(_instancedGroundMistMaterial);
                _instancedGroundMistMaterial = null;
            }

            if (_instancedDustMaterial != null)
            {
                if (Application.isPlaying) Destroy(_instancedDustMaterial);
                else DestroyImmediate(_instancedDustMaterial);
                _instancedDustMaterial = null;
            }

            if (_dustPuffMaterial != null)
            {
                if (Application.isPlaying) Destroy(_dustPuffMaterial);
                else DestroyImmediate(_dustPuffMaterial);
                _dustPuffMaterial = null;
            }

            if (_dustPuffTexture != null)
            {
                if (Application.isPlaying) Destroy(_dustPuffTexture);
                else DestroyImmediate(_dustPuffTexture);
                _dustPuffTexture = null;
            }

            if (_windDebrisMaterial != null)
            {
                if (Application.isPlaying) Destroy(_windDebrisMaterial);
                else DestroyImmediate(_windDebrisMaterial);
                _windDebrisMaterial = null;
            }

            if (_windDebrisAtlas != null)
            {
                if (Application.isPlaying) Destroy(_windDebrisAtlas);
                else DestroyImmediate(_windDebrisAtlas);
                _windDebrisAtlas = null;
            }
        }
    }
}
