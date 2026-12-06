using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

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

        [Header("Sun & Directional Light")]
        [SerializeField] private Light sunLight;
        [Tooltip("Sun pitch angle (deg) for diagonal shadows")]
        [Range(10f, 60f)]
        [SerializeField] private float sunPitchAngle = 32f;
        [Range(-180f, 180f)]
        [SerializeField] private float sunYawAngle = -135f;
        [SerializeField] private Color goldenSunColor = new Color(1.0f, 0.90f, 0.68f, 1.0f);
        [SerializeField] private float sunIntensity = 1.35f;

        [Header("Procedural Volumetric Ground Mist (หมอกเรี่ยพื้นสีเหลืองทอง พร้อมริ้วลำแสงแดด World-Space)")]
        [Tooltip("Spawns a swirling, translucent procedural mist plane that hugs the ground")]
        [SerializeField] private bool enableGroundMist = true;
        [Tooltip("Height above ground where mist plane hovers (meters)")]
        [Range(0.05f, 0.8f)]
        [SerializeField] private float groundMistHeight = 0.20f;
        [Tooltip("Ground mist plane size in meters (large enough to seamlessly cover camera view)")]
        [Range(40f, 120f)]
        [SerializeField] private float groundMistSize = 75f;
        [Tooltip("Warm golden morning / PM 2.5 champagne mist color")]
        [SerializeField] private Color dayGroundMistColor = new Color(0.98f, 0.92f, 0.74f, 0.22f);
        [Tooltip("Sunset warm amber mist color")]
        [SerializeField] private Color duskGroundMistColor = new Color(0.96f, 0.60f, 0.25f, 0.25f);
        [Tooltip("Night moonlit mist color")]
        [SerializeField] private Color nightGroundMistColor = new Color(0.35f, 0.48f, 0.70f, 0.16f);
        [SerializeField] private Material groundMistMaterial;

        [Header("Distance Fog (Disabled by default to prevent top-down viewport blinding)")]
        [SerializeField] private bool enableFog = false;
        [SerializeField] private Color goldenFogColor = new Color(0.92f, 0.80f, 0.48f, 1.0f);
        [SerializeField] private Color duskFogColor = new Color(0.85f, 0.55f, 0.30f, 1.0f);
        [SerializeField] private Color nightFogColor = new Color(0.12f, 0.16f, 0.24f, 1.0f);
        [Range(15f, 60f)]
        [SerializeField] private float fogStartDistance = 40.0f;
        [Range(50f, 150f)]
        [SerializeField] private float fogEndDistance = 90.0f;

        [Header("Airborne Micro-Dust Particles (ฝุ่นละอองทองบางๆ ลอยในอากาศ)")]
        [SerializeField] private bool enableDustMotes = true;
        [Range(10, 100)]
        [SerializeField] private int dustMoteCount = 48;
        [Range(0.04f, 0.3f)]
        [SerializeField] private float dustMoteSize = 0.11f;
        [SerializeField] private Color dayDustColor = new Color(0.96f, 0.88f, 0.66f, 0.42f);
        [SerializeField] private Color duskDustColor = new Color(0.94f, 0.62f, 0.34f, 0.44f);
        [SerializeField] private Color nightDustColor = new Color(0.45f, 0.54f, 0.68f, 0.22f);
        [SerializeField] private Material dustMoteMaterial;

        [Header("Windblown Ruin Debris (เศษใบไม้แห้ง กระดาษ ขี้เถ้าปลิวตามลม)")]
        [SerializeField] private bool enableWindDebris = true;
        [Range(4, 32)]
        [SerializeField] private int windDebrisCount = 16;
        [Range(0.08f, 0.35f)]
        [SerializeField] private float windDebrisSize = 0.18f;
        [SerializeField] private Vector2 windDirection = new Vector2(1.0f, 0.32f);
        [Range(0.2f, 2.0f)]
        [SerializeField] private float windGustStrength = 1.0f;

        [Header("Post-Processing & Volume")]
        [SerializeField] private VolumeProfile targetVolumeProfile;

        private Volume _sceneGlobalVolume;
        private ParticleSystem _dustParticleSystem;
        private ParticleSystem _windDebrisParticleSystem;
        private GameObject _groundMistObject;
        private Material _instancedGroundMistMaterial;
        private Material _instancedDustMaterial;
        private Material _windDebrisMaterial;
        private Texture2D _windDebrisAtlas;
        private float _dustWeatherVisibility = 1f;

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

            DestroyLegacyGodRayContainers();
            if (!Application.isPlaying || IsGameplaySceneActive())
            {
                FindOrCreateReferences();
            }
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
                return;
            }

            DestroyLegacyGodRayContainers();
            FindOrCreateReferences();
            ApplyAtmosphere();
            SetupCameraAndVolume();
            SetupGroundMist();
            SetupDustMotes();
            SetupWindDebris();
            SetAtmosphereVisualsVisible(true);
        }

        private void Start()
        {
            DestroyLegacyGodRayContainers();
            if (Application.isPlaying && !IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
                return;
            }
            ApplyAtmosphere();
            SetupCameraAndVolume();
            SetupGroundMist();
            SetupDustMotes();
            SetupWindDebris();
        }

        private void OnEnable()
        {
            DestroyLegacyGodRayContainers();
            if (Application.isPlaying && !IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
                return;
            }
            ApplyAtmosphere();
            SetupGroundMist();
            SetupDustMotes();
            SetupWindDebris();
        }

        private void Update()
        {
            if (Application.isPlaying && !IsGameplaySceneActive())
            {
                SetAtmosphereVisualsVisible(false);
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

                // Keep micro-dust particulate volume centered around camera view
                if (_dustParticleSystem != null)
                {
                    Vector3 dustPos = camPos;
                    dustPos.y = 1.9f;
                    _dustParticleSystem.transform.position = dustPos;
                }

                // Keep windblown debris emitter slightly upwind of camera view
                if (_windDebrisParticleSystem != null)
                {
                    Vector2 dir = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : new Vector2(0.95f, 0.31f);
                    Vector3 debrisPos = new Vector3(camPos.x - dir.x * 4.5f, 1.6f, camPos.z - dir.y * 4.5f);
                    _windDebrisParticleSystem.transform.position = debrisPos;
                }
            }

            // Sync with DayNightManager
            if (Application.isPlaying && DayNightManager.Instance != null)
            {
                SyncWithDayNightCycle();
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

        private void SetupCameraAndVolume()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.requiresDepthTexture = true;
                    camData.requiresColorTexture = false;
                }
            }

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
                    _sceneGlobalVolume.priority = 1f;
                    _sceneGlobalVolume.weight = 1f;
                }
            }

            if (_sceneGlobalVolume != null)
            {
                if (_sceneGlobalVolume.profile == null)
                {
                    _sceneGlobalVolume.profile = targetVolumeProfile != null ? targetVolumeProfile : ScriptableObject.CreateInstance<VolumeProfile>();
                }
                var profile = _sceneGlobalVolume.profile;
                if (!profile.TryGet<ColorAdjustments>(out var colorAdj))
                {
                    colorAdj = profile.Add<ColorAdjustments>(true);
                }
                colorAdj.active = true;
                colorAdj.contrast.Override(2f); // Crisp contrast so characters and terrain are sharp
                colorAdj.colorFilter.Override(Color.white); // Clean neutral color filter
                colorAdj.postExposure.Override(0.08f);

                if (!profile.TryGet<Bloom>(out var bloom))
                {
                    bloom = profile.Add<Bloom>(true);
                }
                bloom.active = true;
                bloom.threshold.Override(0.90f);
                bloom.intensity.Override(0.40f);
                bloom.scatter.Override(0.70f);
            }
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
            main.maxParticles = dustMoteCount;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 10.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(dustMoteSize * 0.65f, dustMoteSize * 1.95f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = dayDustColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = ps.emission;
            emission.rateOverTime = dustMoteCount / 6.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 4.5f, 22f);
            shape.position = new Vector3(0f, 1.3f, 0f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(dir.x * 0.45f, dir.x * 1.15f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.07f);
            velocity.z = new ParticleSystem.MinMaxCurve(dir.y * 0.45f, dir.y * 1.15f);

            var rotLife = ps.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.separateAxes = false;
            rotLife.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = false;
            noise.strength = 0.22f;
            noise.frequency = 0.35f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var colorLife = ps.colorOverLifetime;
            colorLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.20f), new GradientAlphaKey(1f, 0.80f), new GradientAlphaKey(0f, 1f) }
            );
            colorLife.color = grad;

            if (!ps.isPlaying) ps.Play();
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

        private void SyncWithDayNightCycle()
        {
            var dn = DayNightManager.Instance;
            bool nvgActive = NightCombatItemManager.Instance != null && NightCombatItemManager.Instance.IsNvgActive;
            bool isInhabitedCamp = RuinEnvironmentDresser.IsCurrentStageInhabitedSurvivorCamp();
            bool isNight = dn != null && (dn.IsNight || dn.CurrentDarknessAlpha > 0.005f);
            bool isCampNight = isInhabitedCamp && isNight;

            // Keep building interiors completely clean of exterior ground mist & outdoor windblown debris
            if (BuildingInteriorManager.IsInsideInterior)
            {
                if (RenderSettings.fog) RenderSettings.fog = false;
                if (_groundMistObject != null && _groundMistObject.activeSelf) _groundMistObject.SetActive(false);
                if (_dustParticleSystem != null && _dustParticleSystem.gameObject.activeSelf) _dustParticleSystem.gameObject.SetActive(false);
                if (_windDebrisParticleSystem != null && _windDebrisParticleSystem.gameObject.activeSelf) _windDebrisParticleSystem.gameObject.SetActive(false);
                return;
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

            if (_dustParticleSystem != null && !_dustParticleSystem.gameObject.activeSelf && enableDustMotes)
            {
                _dustParticleSystem.gameObject.SetActive(true);
            }
            if (_windDebrisParticleSystem != null && !_windDebrisParticleSystem.gameObject.activeSelf && enableWindDebris)
            {
                _windDebrisParticleSystem.gameObject.SetActive(true);
            }

            if (dn == null) return;

            // Rain & snow wash dry airborne dust and leaves down smoothly
            bool isWetOrSnow = WeatherManager.Instance != null &&
                               (WeatherManager.Instance.IsRaining ||
                                WeatherManager.Instance.IsSnowing ||
                                WeatherManager.Instance.RainIntensity > 0.15f ||
                                WeatherManager.Instance.SnowParticleIntensity > 0.15f);
            float targetWeatherVis = isWetOrSnow ? 0f : 1f;
            _dustWeatherVisibility = Mathf.MoveTowards(_dustWeatherVisibility, targetWeatherVis, Time.deltaTime * 1.4f);

            Color targetFog = (dn.CurrentPhase == DayNightManager.TimePhase.Night) ? nightFogColor :
                              (dn.CurrentPhase == DayNightManager.TimePhase.Dusk) ? duskFogColor : goldenFogColor;
            Color targetDust = (dn.CurrentPhase == DayNightManager.TimePhase.Night) ? nightDustColor :
                               (dn.CurrentPhase == DayNightManager.TimePhase.Dusk) ? duskDustColor : dayDustColor;
            Color targetMist = (dn.CurrentPhase == DayNightManager.TimePhase.Night) ? nightGroundMistColor :
                               (dn.CurrentPhase == DayNightManager.TimePhase.Dusk) ? duskGroundMistColor : dayGroundMistColor;
            Color targetDebris = (dn.CurrentPhase == DayNightManager.TimePhase.Night)
                ? new Color(0.32f, 0.38f, 0.48f, 0.42f)
                : (dn.CurrentPhase == DayNightManager.TimePhase.Dusk)
                    ? new Color(0.84f, 0.56f, 0.34f, 0.72f)
                    : new Color(0.76f, 0.70f, 0.56f, 0.70f);

            // Subtle biome tinting so ruins feel dusty/ashen, forests feel pollen-rich, and Survivor Camp feels warm & sheltered
            if (isInhabitedCamp)
            {
                targetDust = isNight
                    ? new Color(1.0f, 0.78f, 0.46f, 0.34f) // Cozy campfire-lit floating dust/ember motes
                    : new Color(0.98f, 0.92f, 0.74f, 0.32f);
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
                            targetDust = Color.Lerp(targetDust, new Color(0.86f, 0.94f, 0.64f, targetDust.a), 0.38f);
                            targetDebris = Color.Lerp(targetDebris, new Color(0.62f, 0.68f, 0.40f, targetDebris.a), 0.45f);
                            break;
                        case BiomeType.UrbanRuins:
                        case BiomeType.Highways:
                            targetDust = Color.Lerp(targetDust, new Color(0.90f, 0.82f, 0.68f, targetDust.a), 0.35f);
                            targetDebris = Color.Lerp(targetDebris, new Color(0.74f, 0.68f, 0.58f, targetDebris.a), 0.35f);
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

                // Sync dynamic ground mist color (dim slightly when raining so rain stays crisp)
                if (_instancedGroundMistMaterial != null)
                {
                    targetMist.a *= Mathf.Lerp(0.45f, 1f, _dustWeatherVisibility);
                    Color cur = _instancedGroundMistMaterial.GetColor("_MistColor");
                    _instancedGroundMistMaterial.SetColor("_MistColor", Color.Lerp(cur, targetMist, Time.deltaTime * 2f));
                }
            }

            // Gentle organic wind gust wave (zero-GC)
            float gust = 1f + (Mathf.Sin(Time.time * 0.37f) * 0.28f + Mathf.Sin(Time.time * 0.89f) * 0.14f) * windGustStrength;
            float campRateScale = isInhabitedCamp ? 0.45f : 1.0f;

            // Sync dust motes color & weather-aware emission
            if (_dustParticleSystem != null)
            {
                var main = _dustParticleSystem.main;
                main.startColor = Color.Lerp(main.startColor.color, targetDust, Time.deltaTime * 2f);
                var em = _dustParticleSystem.emission;
                em.rateOverTime = (dustMoteCount / 6.5f) * _dustWeatherVisibility * (isInhabitedCamp ? 0.65f : 1f);
            }

            // Sync windblown debris color & gust emission
            if (_windDebrisParticleSystem != null)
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
