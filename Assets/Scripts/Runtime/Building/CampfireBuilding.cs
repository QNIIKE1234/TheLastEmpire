using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// CampfireBuilding — กองไฟเพื่อการเอาชีวิตรอด
    /// คุณสมบัติ:
    /// - ปล่อยออร่าฟื้นฟูค่าสติ (Sanity Aura +3/วินาที)
    /// - แสงสว่างนำทางในความมืด (Point Light พร้อมเปลวไฟกะพริบสมจริง)
    /// - เปิดระยะการมองเห็นตอนกลางคืนเพิ่มอีก 40% เมื่ออยู่ใกล้กองไฟ
    /// </summary>
    [RequireComponent(typeof(BuildingObject))]
    public class CampfireBuilding : MonoBehaviour
    {
        public static readonly List<CampfireBuilding> ActiveCampfires = new List<CampfireBuilding>();

        [Header("Sanity Aura")]
        [Tooltip("รัศมีของออร่ากองไฟ (เมตร)")]
        [SerializeField] private float auraRadius = 5.0f;

        [Tooltip("อัตราการฟื้นฟูค่าสติ (Sanity/วินาที)")]
        [SerializeField] private float sanityRegenRate = 3.0f;

        [Header("Light Flickering")]
        [SerializeField] private Light fireLight;
        public Light FireLight
        {
            get => fireLight;
            set => fireLight = value;
        }
        [SerializeField] private float minIntensity = 7.5f;
        [SerializeField] private float maxIntensity = 10.5f;
        [SerializeField] private float lightRange = 20.0f;
        [SerializeField] private Color lightColor = new Color(1.0f, 0.72f, 0.34f);

        [Header("Night Vision Expansion")]
        [Tooltip("โบนัสขยายวงรอบตัวผู้เล่น (ตั้ง 0 เพื่อให้แสงอิงตามขอบเขตของตัวกองไฟเองเท่านั้น)")]
        [SerializeField] private float nightVisionBonus = 0.0f;

        [Tooltip("รัศมีตรวจจับว่าผู้เล่นอยู่ใกล้กองไฟ (เมตร)")]
        [SerializeField] private float visionAuraRadius = 10.0f;

        [Tooltip("รัศมีวงสว่างของกองไฟบนหน้าจอ Shader อิงจากตัวกองไฟเอง (เหลือ 4 มุมมืดเมื่ออยู่กลางจอ)")]
        [SerializeField] private float lightHoleRadius = 0.62f;

        [Header("2D 16-Frame Campfire Flame VFX")]
        [SerializeField] private bool enableFlameVfx = true;
        [SerializeField] private MeshRenderer flameRenderer;
        [SerializeField] private float flameWidth = 1.16f;
        [SerializeField] private float flameHeight = 1.46f;
        [SerializeField] private float flameYOffset = 0.14f;
        [SerializeField] private float flameDepthOffset = 0.05f;
        [SerializeField] private float flameFps = 16f;

        public float VisionAuraRadius => visionAuraRadius;
        public float NightVisionBonus => nightVisionBonus;
        public float LightHoleRadius => lightHoleRadius;

        private const string FlameFlipbookShaderName = "Custom/StylizedFlipbookVfx";
        private const string FlameFlipbookTexKey = "Image/VFX/VFX_CampfireFlame_16F";
        private const int FlameCols = 4;
        private const int FlameRows = 4;
        private const int FlameTotalFrames = FlameCols * FlameRows;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");
        private static readonly int PropUvRect = Shader.PropertyToID("_UvRect");

        private static Mesh s_flameQuadMesh;
        private static Material s_sharedFlameMaterial;
        private static Texture2D s_sharedFlameTexture;
        private static Camera s_cachedCam;

        private PlayerController _activePlayer;
        private bool _isPlayerInsideAura = false;
        private float _flickerSeed;
        private Transform _flameTransform;
        private MeshRenderer _flameRenderer;
        private MaterialPropertyBlock _flameMpb;
        private float _flameTimer = 0f;
        private int _lastFlameFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticVfxState()
        {
            s_flameQuadMesh = null;
            s_sharedFlameMaterial = null;
            s_sharedFlameTexture = null;
            s_cachedCam = null;
        }

        private void OnEnable()
        {
            if (!ActiveCampfires.Contains(this))
            {
                ActiveCampfires.Add(this);
            }
            if (_flameTransform != null && _flameRenderer != null)
            {
                UpdateFlame2DVfx(0.5f);
            }
        }

        private void OnDisable()
        {
            ActiveCampfires.Remove(this);
            if (_activePlayer != null && _isPlayerInsideAura)
            {
                _activePlayer.RemoveSanityAura(sanityRegenRate);
                _isPlayerInsideAura = false;
                _activePlayer = null;
            }
        }

        private void Awake()
        {
            _flickerSeed = Random.Range(0f, 1000f);
            if (fireLight == null)
            {
                fireLight = GetComponentInChildren<Light>();
            }
            if (fireLight != null)
            {
                fireLight.color = lightColor;
                fireLight.range = lightRange;
                // Keep PointLight cleanly above the ground/logs (never buried underground by Z-up prefab rotation!)
                fireLight.transform.position = transform.position + Vector3.up * 0.95f;
            }
        }

        private void Start()
        {
            if (fireLight == null)
            {
                fireLight = GetComponentInChildren<Light>();
            }
            if (fireLight != null)
            {
                fireLight.color = lightColor;
                fireLight.range = lightRange;
                // Keep PointLight cleanly above the ground/logs (never buried underground by Z-up prefab rotation!)
                fireLight.transform.position = transform.position + Vector3.up * 0.95f;
            }

            // สร้างเปลวไฟ 2D VFX 16 เฟรม (4x4 Flipbook, 1 DrawCall, Zero GC)
            if (enableFlameVfx)
            {
                SetupFlame2DVfx();
            }

            // สร้าง Trigger สำหรับเช็คระยะออร่ากองไฟ (Aura Trigger) แยกต่างหาก ไม่ทับ Physical Collider
            SphereCollider auraTrigger = gameObject.AddComponent<SphereCollider>();
            auraTrigger.isTrigger = true;
            auraTrigger.radius = auraRadius;
            auraTrigger.center = transform.InverseTransformPoint(transform.position + Vector3.up * 0.4f);
        }

        private void Update()
        {
            float noise = Mathf.PerlinNoise(Time.time * 6.5f, _flickerSeed);
            if (fireLight != null)
            {
                fireLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, noise);
            }

            if (_flameTransform != null && _flameRenderer != null && _flameRenderer.enabled)
            {
                UpdateFlame2DVfx(noise);
            }
        }

        private static void EnsureSharedFlameAssets()
        {
            if (s_flameQuadMesh == null)
            {
                // Centered unit quad matching Unity built-in Quad so pre-wired & fallback align identically
                s_flameQuadMesh = new Mesh { name = "CampfireFlame2DQuad" };
                s_flameQuadMesh.vertices = new Vector3[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f)
                };
                s_flameQuadMesh.uv = new Vector2[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f)
                };
                s_flameQuadMesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
                s_flameQuadMesh.RecalculateBounds();
            }

            if (s_sharedFlameTexture == null)
            {
                s_sharedFlameTexture = AddressableManager.LoadAsset<Texture2D>(FlameFlipbookTexKey);
                if (s_sharedFlameTexture == null)
                {
                    s_sharedFlameTexture = Resources.Load<Texture2D>(FlameFlipbookTexKey);
                }
            }

            if (s_sharedFlameMaterial == null)
            {
                Shader sh = Shader.Find(FlameFlipbookShaderName);
                if (sh != null)
                {
                    s_sharedFlameMaterial = new Material(sh) { name = "SharedCampfireFlame16FMat" };
                    if (s_sharedFlameTexture != null)
                    {
                        s_sharedFlameMaterial.SetTexture(PropMainTex, s_sharedFlameTexture);
                    }
                    s_sharedFlameMaterial.SetColor(PropTintColor, Color.white);
                    s_sharedFlameMaterial.SetFloat(PropEmissionStrength, 1.45f);
                    s_sharedFlameMaterial.SetFloat(PropOpacity, 0.96f);
                }
            }
            else if (s_sharedFlameTexture != null && s_sharedFlameMaterial.GetTexture(PropMainTex) == null)
            {
                s_sharedFlameMaterial.SetTexture(PropMainTex, s_sharedFlameTexture);
            }
        }

        private void SetupFlame2DVfx()
        {
            if (_flameRenderer != null) return;

            // Prefer pre-attached prefab child MeshRenderer (zero runtime GameObject/AddComponent allocation!)
            if (flameRenderer != null)
            {
                _flameRenderer = flameRenderer;
                _flameTransform = flameRenderer.transform;
            }
            else
            {
                Transform existing = transform.Find("CampfireFlame2D_16F");
                if (existing != null)
                {
                    _flameRenderer = existing.GetComponent<MeshRenderer>();
                    if (_flameRenderer != null)
                    {
                        _flameTransform = existing;
                    }
                }
            }

            // Fallback only if a campfire was created at runtime without the pre-wired prefab child
            if (_flameRenderer == null)
            {
                EnsureSharedFlameAssets();
                if (s_sharedFlameMaterial == null || s_flameQuadMesh == null) return;

                Transform existing = transform.Find("CampfireFlame2D_16F");
                GameObject flameGo = existing != null ? existing.gameObject : new GameObject("CampfireFlame2D_16F");
                if (existing == null)
                {
                    flameGo.transform.SetParent(transform, false);
                }

                MeshFilter mf = flameGo.GetComponent<MeshFilter>();
                if (mf == null) mf = flameGo.AddComponent<MeshFilter>();
                mf.sharedMesh = s_flameQuadMesh;

                _flameRenderer = flameGo.GetComponent<MeshRenderer>();
                if (_flameRenderer == null) _flameRenderer = flameGo.AddComponent<MeshRenderer>();
                _flameRenderer.sharedMaterial = s_sharedFlameMaterial;
                _flameRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _flameRenderer.receiveShadows = false;
                _flameRenderer.lightProbeUsage = LightProbeUsage.Off;
                _flameRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _flameTransform = flameGo.transform;
            }

            _flameMpb = new MaterialPropertyBlock();
            _flameTimer = _flickerSeed * 0.13f;
            _lastFlameFrame = -1;

            ApplyFlameFrame(0);
            UpdateFlame2DVfx(0.5f);
        }

        private void UpdateFlame2DVfx(float flickerNoise)
        {
            // Step 16-frame 4x4 flipbook loop smoothly
            _flameTimer += Time.deltaTime * Mathf.Max(4f, flameFps);
            int frame = Mathf.FloorToInt(_flameTimer) % FlameTotalFrames;
            if (frame < 0) frame += FlameTotalFrames;
            if (frame != _lastFlameFrame)
            {
                ApplyFlameFrame(frame);
                _lastFlameFrame = frame;
            }

            // Face top-down camera cleanly while standing upright so flames lick upward from the logs
            Vector3 screenUpOffset = Vector3.zero;
            if (s_cachedCam == null || !s_cachedCam.isActiveAndEnabled)
            {
                s_cachedCam = Camera.main;
            }
            if (s_cachedCam != null)
            {
                Vector3 camFwd = s_cachedCam.transform.forward;
                Vector3 flatDir = new Vector3(-camFwd.x, 0f, -camFwd.z);
                if (flatDir.sqrMagnitude > 0.0001f)
                {
                    Vector3 toCamFlat = flatDir.normalized;
                    // Tilt slightly back toward the top-down camera (~24 deg) & nudge slightly away from camera
                    // so the flame base sits dead-center on the crossed logs in top-down perspective
                    Quaternion upright = Quaternion.LookRotation(toCamFlat, Vector3.up);
                    _flameTransform.rotation = upright * Quaternion.Euler(-24f, 0f, 0f);
                    screenUpOffset = -toCamFlat * flameDepthOffset;
                }
            }

            // Anchor cleanly in world-space right above the crossed logs center (immune to Z-up FBX root rotation!)
            float pulseX = Mathf.Lerp(0.95f, 1.05f, flickerNoise);
            float pulseY = Mathf.Lerp(0.93f, 1.09f, flickerNoise);
            float curH = flameHeight * pulseY;
            _flameTransform.position = transform.position + Vector3.up * (flameYOffset + curH * 0.5f) + screenUpOffset;

            // Gentle organic breath synced with campfire light flicker
            Vector3 lossy = transform.lossyScale;
            float invX = Mathf.Abs(lossy.x) > 0.001f ? 1f / lossy.x : 1f;
            float invY = Mathf.Abs(lossy.y) > 0.001f ? 1f / lossy.y : 1f;
            float invZ = Mathf.Abs(lossy.z) > 0.001f ? 1f / lossy.z : 1f;
            _flameTransform.localScale = new Vector3(flameWidth * pulseX * invX, curH * invY, invZ);
        }

        private void ApplyFlameFrame(int frameIndex)
        {
            if (_flameRenderer == null || _flameMpb == null) return;
            int col = frameIndex % FlameCols;
            int row = frameIndex / FlameCols;
            float uScale = 1f / FlameCols;
            float vScale = 1f / FlameRows;
            float uOff = col * uScale;
            // PNG row 0 is at the top -> Unity UV v = 1 - (row + 1) * vScale
            float vOff = 1f - (row + 1) * vScale;

            _flameMpb.SetVector(PropUvRect, new Vector4(uScale, vScale, uOff, vOff));
            _flameRenderer.SetPropertyBlock(_flameMpb);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                PlayerController player = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
                if (player != null && !player.IsRemotePlayer && !_isPlayerInsideAura)
                {
                    _activePlayer = player;
                    _isPlayerInsideAura = true;
                    _activePlayer.AddSanityAura(sanityRegenRate);
                    Debug.Log("[Campfire] Local player entered campfire warmth: Gained Sanity recovery aura.");
                }
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                PlayerController player = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
                if (player != null && !player.IsRemotePlayer && _activePlayer == player && _isPlayerInsideAura)
                {
                    _activePlayer.RemoveSanityAura(sanityRegenRate);
                    _isPlayerInsideAura = false;
                    _activePlayer = null;
                    Debug.Log("[Campfire] Local player left campfire warmth: Removed Sanity aura.");
                }
            }
        }

        private void OnDestroy()
        {
            ActiveCampfires.Remove(this);
            if (_activePlayer != null && _isPlayerInsideAura)
            {
                _activePlayer.RemoveSanityAura(sanityRegenRate);
                _isPlayerInsideAura = false;
                _activePlayer = null;
            }
        }
    }
}

