using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// 8-Frame Animated 2D Stylized Jagged Flamethrower Stream VFX (ZERO ParticleSystem, ZERO per-frame GC).
    /// Renders a sleek, long jagged roaring fire jet anchored at the gun barrel using an 8-frame (2x4) flipbook
    /// sprite sheet (VFX_FlamethrowerStream_8F + Custom/StylizedFlipbookVfx, 1 draw call, 0 shadows).
    /// Also hosts the shared zero-GC StylizedFlamePuff pool reused by FlamethrowerFireballVfx & StylizedGunVfx explosions.
    /// </summary>
    public class FlamethrowerConeVfx : MonoBehaviour
    {
        [Header("8-Frame Jagged Flame Stream Settings")]
        [SerializeField] private float coneAngle = 20f;
        [SerializeField] private float coneRadius = 0.12f;
        [SerializeField] private float flameSpeed = 11.5f;
        [SerializeField] private float flameLifetime = 0.45f;
        [SerializeField] private float streamLength = 5.4f;
        [SerializeField] private float streamWidth = 1.65f;
        [SerializeField] private float flipbookFps = 18f;
        [SerializeField] private bool enableLight = true;
        [SerializeField] private float lightIntensity = 3.2f;
        [SerializeField] private float lightRange = 6.5f;

        private const string FlipbookShaderName = "Custom/StylizedFlipbookVfx";
        private const string StreamTexKey = "Image/VFX/VFX_FlamethrowerStream_8F";
        private const int StreamCols = 2;
        private const int StreamRows = 4;
        private const int StreamTotalFrames = StreamCols * StreamRows;

        private const string PuffShaderName = "Custom/StylizedInkBurst";
        private const string FlamePuffTexKey = "Image/VFX/VFX_StylizedFlame";
        private const int PrewarmPuffCount = 24;
        private const int MaxPuffPoolSize = 64;

        // Shader property IDs
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");
        private static readonly int PropUvRect = Shader.PropertyToID("_UvRect");
        private static readonly int PropInkColor = Shader.PropertyToID("_InkColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropInkStrength = Shader.PropertyToID("_InkStrength");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");

        // Shared static meshes/materials (1 material per shader -> SRP Batcher friendly, 0 leaks)
        private static Mesh s_streamCrossMesh;
        private static Material s_sharedStreamMaterial;
        private static Texture2D s_sharedStreamTexture;

        private static Mesh s_puffQuadMesh;
        private static Material s_sharedPuffMaterial;
        private static Texture2D s_sharedFlamePuffTexture;
        private static Camera s_cachedCam;

        // Global zero-GC pool for billowing 2D stylized flame puffs (used by Fireball trail & 2D Explosions)
        private static readonly Queue<StylizedFlamePuff> s_puffPool = new Queue<StylizedFlamePuff>(MaxPuffPoolSize);
        private static readonly List<StylizedFlamePuff> s_activePuffs = new List<StylizedFlamePuff>(MaxPuffPoolSize);
        private static Transform s_puffPoolRoot;

        private MeshRenderer _streamRenderer;
        private MaterialPropertyBlock _streamMpb;
        private Light _flameLight;

        private bool _isFiring = false;
        private bool _isConfigured = false;
        private float _streamIntensity = 0f;
        private float _frameAccumulator = 0f;
        private int _currentFrame = 0;
        private float _seedOffset = 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_puffPool.Clear();
            s_activePuffs.Clear();
            s_puffPoolRoot = null;
            s_streamCrossMesh = null;
            s_sharedStreamMaterial = null;
            s_sharedStreamTexture = null;
            s_puffQuadMesh = null;
            s_sharedPuffMaterial = null;
            s_sharedFlamePuffTexture = null;
            s_cachedCam = null;
        }

        /// <summary>
        /// Pre-allocates shared 8-frame flame stream assets & pooled 2D flame puffs during ObjectPoolManager initialization.
        /// </summary>
        public static void Prewarm(int count = PrewarmPuffCount)
        {
            EnsureSharedAssets();
            EnsurePuffPoolRoot();

            int target = Mathf.Clamp(count, 0, MaxPuffPoolSize);
            int totalExisting = s_puffPool.Count + s_activePuffs.Count;
            for (int i = totalExisting; i < target; i++)
            {
                StylizedFlamePuff puff = CreatePooledPuff();
                puff.gameObject.SetActive(false);
                s_puffPool.Enqueue(puff);
            }
        }

        /// <summary>
        /// Backwards-compatible accessor returning the shared stylized 2D flame puff material.
        /// </summary>
        public static Material GetOrCreateFlameMaterial()
        {
            EnsureSharedAssets();
            return s_sharedPuffMaterial;
        }

        public static Mesh GetOrCreatePuffQuadMesh()
        {
            EnsureSharedAssets();
            return s_puffQuadMesh;
        }

        private void Awake()
        {
            _seedOffset = Random.Range(0f, 50f);
            EnsureConfigured();
            if (Application.isPlaying && !_isFiring)
            {
                SetFiring(false, immediate: true);
            }
        }

        private void OnEnable()
        {
            EnsureConfigured();
            if (Application.isPlaying && !_isFiring)
            {
                SetFiring(false, immediate: true);
            }
        }

        private void OnDisable()
        {
            _isFiring = false;
            _streamIntensity = 0f;
            if (_streamRenderer != null) _streamRenderer.enabled = false;
            if (_flameLight != null) _flameLight.enabled = false;
        }

        public void EnsureConfigured()
        {
            if (_isConfigured && _streamRenderer != null) return;

            // Silence and disable any legacy ParticleSystem or old jet backing mesh on this object/children
            DisableLegacyVisuals();
            EnsureSharedAssets();

            Transform streamChild = transform.Find("StylizedFlameStream8F");
            GameObject streamGo;
            if (streamChild != null)
            {
                streamGo = streamChild.gameObject;
                _streamRenderer = streamGo.GetComponent<MeshRenderer>();
            }
            else
            {
                streamGo = new GameObject("StylizedFlameStream8F");
                streamGo.transform.SetParent(transform, false);
                streamGo.transform.localPosition = Vector3.zero;
                streamGo.transform.localRotation = Quaternion.identity;

                MeshFilter mf = streamGo.AddComponent<MeshFilter>();
                mf.sharedMesh = s_streamCrossMesh;

                _streamRenderer = streamGo.AddComponent<MeshRenderer>();
                _streamRenderer.sharedMaterial = s_sharedStreamMaterial;
                _streamRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _streamRenderer.receiveShadows = false;
                _streamRenderer.lightProbeUsage = LightProbeUsage.Off;
                _streamRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            if (_streamRenderer != null)
            {
                MeshFilter mf = _streamRenderer.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh == null) mf.sharedMesh = s_streamCrossMesh;
                if (_streamRenderer.sharedMaterial == null) _streamRenderer.sharedMaterial = s_sharedStreamMaterial;
                _streamRenderer.enabled = false;
            }

            if (_streamMpb == null) _streamMpb = new MaterialPropertyBlock();

            if (enableLight)
            {
                _flameLight = GetComponentInChildren<Light>(true);
                if (_flameLight == null)
                {
                    GameObject lightGo = new GameObject("FlameLight");
                    lightGo.transform.SetParent(transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 0.1f, 1.4f);
                    _flameLight = lightGo.AddComponent<Light>();
                    _flameLight.type = LightType.Point;
                    _flameLight.shadows = LightShadows.None;
                }
                _flameLight.color = new Color(1f, 0.48f, 0.10f, 1f);
                _flameLight.range = lightRange;
                _flameLight.intensity = lightIntensity;
                _flameLight.shadows = LightShadows.None;
                _flameLight.enabled = false;
            }

            _isConfigured = true;
        }

        private void DisableLegacyVisuals()
        {
            ParticleSystem[] legacySystems = GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < legacySystems.Length; i++)
            {
                if (legacySystems[i] == null) continue;
                legacySystems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                legacySystems[i].Clear(true);
                var em = legacySystems[i].emission;
                em.enabled = false;

                ParticleSystemRenderer psr = legacySystems[i].GetComponent<ParticleSystemRenderer>();
                if (psr != null) psr.enabled = false;
            }

            Transform oldJet = transform.Find("StylizedFlameJetCore");
            if (oldJet != null) oldJet.gameObject.SetActive(false);
        }

        public void UpdateAimTransform(Vector3 playerPos, Vector3 aimDir, float forwardOffset = 0.95f, float heightOffset = 0.35f)
        {
            Vector3 flatDir = aimDir;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            flatDir.Normalize();

            transform.position = playerPos + flatDir * forwardOffset + Vector3.up * heightOffset;
            transform.rotation = Quaternion.LookRotation(flatDir, Vector3.up);
        }

        public void SetFiring(bool firing, bool immediate = false)
        {
            if (firing && !gameObject.activeSelf)
            {
                _isFiring = true;
                gameObject.SetActive(true);
            }

            EnsureConfigured();
            if (!immediate && _isFiring == firing)
            {
                return;
            }

            bool wasFiring = _isFiring;
            _isFiring = firing;

            if (firing && !wasFiring)
            {
                _currentFrame = Random.Range(0, StreamTotalFrames);
                _frameAccumulator = 0f;
            }
            else if (!firing && immediate)
            {
                _streamIntensity = 0f;
                if (_streamRenderer != null) _streamRenderer.enabled = false;
                if (_flameLight != null) _flameLight.enabled = false;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_isFiring)
            {
                _streamIntensity = Mathf.MoveTowards(_streamIntensity, 1f, dt * 13f);
            }
            else
            {
                _streamIntensity = Mathf.MoveTowards(_streamIntensity, 0f, dt * 7.5f);
            }

            bool showStream = _streamIntensity > 0.01f;
            if (_streamRenderer != null)
            {
                if (_streamRenderer.enabled != showStream) _streamRenderer.enabled = showStream;
                if (showStream)
                {
                    float fps = Mathf.Clamp(flipbookFps, 10f, 30f);
                    _frameAccumulator += dt * fps;
                    if (_frameAccumulator >= 1f)
                    {
                        int step = Mathf.FloorToInt(_frameAccumulator);
                        _frameAccumulator -= step;
                        _currentFrame = (_currentFrame + step) % StreamTotalFrames;
                    }

                    // Smooth length ignite punch-in + subtle flame pulse
                    float baseLen = streamLength > 0.5f ? streamLength : Mathf.Max(4.2f, flameSpeed * flameLifetime);
                    float baseWid = streamWidth > 0.3f ? streamWidth : 1.65f;
                    float pulse = 0.96f + Mathf.PerlinNoise(Time.time * 22f + _seedOffset, 1.1f) * 0.10f;
                    float lenScale = baseLen * Mathf.Lerp(0.32f, 1.0f, _streamIntensity) * pulse;
                    float widScale = baseWid * Mathf.Lerp(0.55f, 1.0f, _streamIntensity);
                    _streamRenderer.transform.localScale = new Vector3(widScale, widScale, lenScale);

                    // Compute UV sub-rect for current frame (2 cols x 4 rows, Unity UV bottom-left origin)
                    int col = _currentFrame % StreamCols;
                    int rowFromTop = _currentFrame / StreamCols;
                    int rowFromBottom = (StreamRows - 1) - rowFromTop;
                    float sx = 1f / StreamCols;
                    float sy = 1f / StreamRows;

                    if (_streamMpb == null) _streamMpb = new MaterialPropertyBlock();
                    _streamMpb.SetColor(PropTintColor, Color.white);
                    _streamMpb.SetFloat(PropEmissionStrength, 1.38f);
                    _streamMpb.SetFloat(PropOpacity, _streamIntensity);
                    _streamMpb.SetVector(PropUvRect, new Vector4(sx, sy, col * sx, rowFromBottom * sy));
                    _streamRenderer.SetPropertyBlock(_streamMpb);
                }
            }

            if (_flameLight != null)
            {
                bool showLight = enableLight && _streamIntensity > 0.02f;
                if (_flameLight.enabled != showLight) _flameLight.enabled = showLight;
                if (showLight)
                {
                    float noise = 0.85f + Mathf.PerlinNoise(Time.time * 18f + _seedOffset, 0.5f) * 0.35f;
                    _flameLight.intensity = lightIntensity * _streamIntensity * noise;
                }
            }
        }

        /// <summary>
        /// Spawns a single world-space pooled 2D stylized flame puff (used by FlamethrowerFireballVfx & 2D Explosions).
        /// </summary>
        public static void SpawnFlamePuff(
            Vector3 worldPos,
            Vector3 initialVelocity,
            float startScale,
            float endScale,
            float lifetime,
            float emission = 1.85f,
            Color? overrideGlow = null,
            Color? overrideCore = null,
            float inkStrength = 1f)
        {
            StylizedFlamePuff puff = AcquirePuff();
            if (puff == null || s_sharedPuffMaterial == null) return;

            puff.Launch(
                pos: worldPos,
                velocity: initialVelocity,
                startScale: startScale,
                endScale: endScale,
                lifetime: lifetime,
                rollDeg: Random.Range(0f, 360f),
                rollSpeedDeg: Random.Range(-220f, 220f),
                emission: emission,
                overrideGlow: overrideGlow,
                overrideCore: overrideCore,
                inkStrength: inkStrength);
        }

        // =========================================================================
        //  Pooled 2D Stylized Flame Puff Lifecycle (Shared by Fireball & Explosions)
        // =========================================================================

        private static void EnsurePuffPoolRoot()
        {
            if (s_puffPoolRoot != null) return;

            s_puffPool.Clear();
            s_activePuffs.Clear();

            GameObject root = new GameObject("[Pool] StylizedFlamePuffs");
            s_puffPoolRoot = root.transform;
        }

        private static StylizedFlamePuff CreatePooledPuff()
        {
            GameObject go = new GameObject("StylizedFlamePuff");
            if (s_puffPoolRoot != null) go.transform.SetParent(s_puffPoolRoot, false);
            StylizedFlamePuff puff = go.AddComponent<StylizedFlamePuff>();
            puff.Init(s_puffQuadMesh, s_sharedPuffMaterial);
            return puff;
        }

        private static StylizedFlamePuff AcquirePuff()
        {
            EnsureSharedAssets();
            EnsurePuffPoolRoot();

            while (s_puffPool.Count > 0)
            {
                StylizedFlamePuff item = s_puffPool.Dequeue();
                if (item != null)
                {
                    item.gameObject.SetActive(true);
                    s_activePuffs.Add(item);
                    return item;
                }
            }

            if (s_activePuffs.Count >= MaxPuffPoolSize)
            {
                for (int i = 0; i < s_activePuffs.Count; i++)
                {
                    StylizedFlamePuff oldest = s_activePuffs[i];
                    if (oldest != null)
                    {
                        s_activePuffs.RemoveAt(i);
                        s_activePuffs.Add(oldest);
                        oldest.gameObject.SetActive(true);
                        return oldest;
                    }
                    s_activePuffs.RemoveAt(i);
                    i--;
                }
            }

            StylizedFlamePuff created = CreatePooledPuff();
            s_activePuffs.Add(created);
            return created;
        }

        private static void ReturnPuff(StylizedFlamePuff puff)
        {
            if (puff == null) return;
            s_activePuffs.Remove(puff);
            puff.gameObject.SetActive(false);
            if (s_puffPoolRoot != null && s_puffPool.Count < MaxPuffPoolSize)
            {
                s_puffPool.Enqueue(puff);
            }
            else
            {
                Destroy(puff.gameObject);
            }
        }

        private sealed class StylizedFlamePuff : MonoBehaviour
        {
            private MeshFilter _mf;
            private MeshRenderer _mr;
            private MaterialPropertyBlock _mpb;

            private Vector3 _velocity;
            private float _elapsed;
            private float _lifetime;
            private float _startScale;
            private float _endScale;
            private float _rollDeg;
            private float _rollSpeedDeg;
            private float _emission;
            private float _inkStrength;
            private bool _useOverrideColors;
            private Color _overrideGlow;
            private Color _overrideCore;
            private bool _playing;

            private static readonly Color InkBlack = new Color(0.02f, 0.015f, 0.02f, 1f);
            private static readonly Color ColGold = new Color(1.00f, 0.72f, 0.14f, 1f);
            private static readonly Color ColOrange = new Color(1.00f, 0.38f, 0.06f, 1f);
            private static readonly Color ColCrimson = new Color(0.88f, 0.12f, 0.03f, 1f);
            private static readonly Color ColEmber = new Color(0.32f, 0.08f, 0.04f, 1f);
            private static readonly Color CoreHot = new Color(1.00f, 0.98f, 0.84f, 1f);
            private static readonly Color CoreWarm = new Color(1.00f, 0.66f, 0.16f, 1f);

            public void Init(Mesh quadMesh, Material sharedMat)
            {
                _mf = gameObject.AddComponent<MeshFilter>();
                _mf.sharedMesh = quadMesh;

                _mr = gameObject.AddComponent<MeshRenderer>();
                _mr.sharedMaterial = sharedMat;
                _mr.shadowCastingMode = ShadowCastingMode.Off;
                _mr.receiveShadows = false;
                _mr.lightProbeUsage = LightProbeUsage.Off;
                _mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                _mpb = new MaterialPropertyBlock();
            }

            public void Launch(
                Vector3 pos,
                Vector3 velocity,
                float startScale,
                float endScale,
                float lifetime,
                float rollDeg,
                float rollSpeedDeg,
                float emission,
                Color? overrideGlow,
                Color? overrideCore,
                float inkStrength)
            {
                _velocity = velocity;
                _elapsed = 0f;
                _lifetime = Mathf.Max(0.12f, lifetime);
                _startScale = startScale;
                _endScale = endScale;
                _rollDeg = rollDeg;
                _rollSpeedDeg = rollSpeedDeg;
                _emission = emission;
                _inkStrength = inkStrength;
                _useOverrideColors = overrideGlow.HasValue;
                _overrideGlow = overrideGlow ?? ColOrange;
                _overrideCore = overrideCore ?? CoreHot;
                _playing = true;

                transform.position = pos;
                transform.localScale = Vector3.one * startScale;
                ApplyBillboard();
                ApplyShaderState(0f);
            }

            private void Update()
            {
                if (!_playing) return;

                float dt = Time.deltaTime;
                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / _lifetime);

                float drag = Mathf.Exp(-2.6f * dt);
                _velocity.x *= drag;
                _velocity.z *= drag;
                _velocity.y = Mathf.Min(_velocity.y + 0.85f * dt, 1.55f);
                transform.position += _velocity * dt;

                float easedScale = 1f - (1f - t) * (1f - t);
                float scale = Mathf.Lerp(_startScale, _endScale, easedScale);
                transform.localScale = Vector3.one * scale;

                _rollDeg += _rollSpeedDeg * dt;
                ApplyBillboard();
                ApplyShaderState(t);

                if (_elapsed >= _lifetime)
                {
                    _playing = false;
                    ReturnPuff(this);
                }
            }

            private void ApplyBillboard()
            {
                if (s_cachedCam == null || !s_cachedCam.isActiveAndEnabled)
                {
                    s_cachedCam = Camera.main;
                }
                if (s_cachedCam != null)
                {
                    transform.rotation = s_cachedCam.transform.rotation * Quaternion.Euler(0f, 0f, _rollDeg);
                }
                else
                {
                    transform.rotation = Quaternion.Euler(60f, 0f, _rollDeg);
                }
            }

            private void ApplyShaderState(float t)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();

                Color glow;
                Color core;
                if (_useOverrideColors)
                {
                    glow = Color.Lerp(_overrideGlow, _overrideGlow * 0.42f, t);
                    glow.a = 1f;
                    core = Color.Lerp(_overrideCore, _overrideGlow, Mathf.Clamp01(t * 1.25f));
                }
                else
                {
                    if (t < 0.30f) glow = Color.Lerp(ColGold, ColOrange, t / 0.30f);
                    else if (t < 0.72f) glow = Color.Lerp(ColOrange, ColCrimson, (t - 0.30f) / 0.42f);
                    else glow = Color.Lerp(ColCrimson, ColEmber, (t - 0.72f) / 0.28f);
                    core = Color.Lerp(CoreHot, CoreWarm, Mathf.Clamp01(t * 1.35f));
                }

                float fadeIn = Mathf.Clamp01(t / 0.08f);
                float emission = _emission * Mathf.Lerp(1.10f, 0.72f, t);

                _mpb.SetColor(PropInkColor, InkBlack);
                _mpb.SetColor(PropGlowColor, glow);
                _mpb.SetColor(PropCoreColor, core);
                _mpb.SetFloat(PropEmissionStrength, emission);
                _mpb.SetFloat(PropInkStrength, _inkStrength);
                _mpb.SetFloat(PropProgress, t);
                _mpb.SetFloat(PropOpacity, fadeIn * 0.96f);
                _mr.SetPropertyBlock(_mpb);
            }

            private void OnDestroy()
            {
                s_activePuffs.Remove(this);
            }
        }

        // =========================================================================
        //  Shared Meshes, Textures & Materials
        // =========================================================================

        private static void EnsureSharedAssets()
        {
            if (s_streamCrossMesh == null)
            {
                s_streamCrossMesh = BuildStreamCrossedQuadMesh();
            }
            if (s_puffQuadMesh == null)
            {
                s_puffQuadMesh = BuildCenteredQuadMesh();
            }

            if (s_sharedStreamTexture == null)
            {
                s_sharedStreamTexture = LoadVfxTexture(StreamTexKey, "VFX_FlamethrowerStream_8F");
            }
            if (s_sharedFlamePuffTexture == null)
            {
                s_sharedFlamePuffTexture = LoadVfxTexture(FlamePuffTexKey, "VFX_StylizedFlame");
            }

            if (s_sharedStreamMaterial == null)
            {
                Shader streamShader = Shader.Find(FlipbookShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (streamShader != null)
                {
                    s_sharedStreamMaterial = new Material(streamShader) { name = "Mat_StylizedFlameStream8F_Shared" };
                    if (s_sharedStreamTexture != null)
                    {
                        s_sharedStreamMaterial.SetTexture(PropMainTex, s_sharedStreamTexture);
                    }
                }
            }

            if (s_sharedPuffMaterial == null)
            {
                Shader puffShader = Shader.Find(PuffShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (puffShader != null)
                {
                    s_sharedPuffMaterial = new Material(puffShader) { name = "Mat_StylizedFlamePuff_Shared" };
                    if (s_sharedFlamePuffTexture != null)
                    {
                        s_sharedPuffMaterial.SetTexture(PropMainTex, s_sharedFlamePuffTexture);
                    }
                }
            }
        }

        private static Texture2D LoadVfxTexture(string addressableKey, string fileNameNoExt)
        {
            Texture2D tex = AddressableManager.LoadAsset<Texture2D>(addressableKey);
            if (tex != null) return tex;

            tex = Resources.Load<Texture2D>(fileNameNoExt);
            if (tex != null) return tex;

#if UNITY_EDITOR
            tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                $"Assets/Resources_Addressable/Image/VFX/{fileNameNoExt}.png");
            if (tex != null) return tex;
#endif
            return null;
        }

        /// <summary>
        /// Builds 2 crossed directional quads anchored at nozzle (z=0) to stream tip (z=1),
        /// tilted ±22° around +Z so the 8-frame jagged flame stream reads boldly from top-down cameras.
        /// uv.x = 0 (left nozzle) -> 1 (right spiky flame tips), uv.y = 0..1 across flame width.
        /// </summary>
        private static Mesh BuildStreamCrossedQuadMesh()
        {
            const float halfW = 0.50f;
            const float zStart = -0.05f;
            const float zEnd = 1.00f;

            Vector3[] verts = new Vector3[8];
            Vector2[] uvs = new Vector2[8];
            int[] tris = new int[12];

            float[] tilts = { 22f * Mathf.Deg2Rad, -22f * Mathf.Deg2Rad };
            for (int q = 0; q < 2; q++)
            {
                float c = Mathf.Cos(tilts[q]);
                float s = Mathf.Sin(tilts[q]);
                int vi = q * 4;

                verts[vi + 0] = new Vector3(-halfW * c, -halfW * s, zStart);
                verts[vi + 1] = new Vector3( halfW * c,  halfW * s, zStart);
                verts[vi + 2] = new Vector3(-halfW * c, -halfW * s, zEnd);
                verts[vi + 3] = new Vector3( halfW * c,  halfW * s, zEnd);

                uvs[vi + 0] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(0f, 1f);
                uvs[vi + 2] = new Vector2(1f, 0f);
                uvs[vi + 3] = new Vector2(1f, 1f);

                int ti = q * 6;
                tris[ti + 0] = vi + 0;
                tris[ti + 1] = vi + 2;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 1;
                tris[ti + 4] = vi + 2;
                tris[ti + 5] = vi + 3;
            }

            Mesh m = new Mesh { name = "StylizedFlameStream8FCrossQuad" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCenteredQuadMesh()
        {
            Mesh m = new Mesh { name = "StylizedFlamePuffQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.45f, 0.08f, 0.75f);
            float dist = streamLength > 0.5f ? streamLength : flameSpeed * flameLifetime;
            Vector3 origin = transform.position;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            float halfW = (streamWidth > 0.3f ? streamWidth : 1.65f) * 0.5f;

            Gizmos.DrawLine(origin, origin + fwd * dist + right * halfW);
            Gizmos.DrawLine(origin, origin + fwd * dist - right * halfW);
            Gizmos.DrawWireSphere(origin + fwd * dist, halfW * 0.5f);
        }
    }
}
