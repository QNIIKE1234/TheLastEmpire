using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// 2D Stylized Black-Ink & Molten-Fire Flamethrower Cone VFX (ZERO ParticleSystem, ZERO per-frame GC).
    /// Emits world-space pooled camera-facing 2D swirling comic flame puffs (VFX_StylizedFlame + Custom/StylizedInkBurst)
    /// so sweeping the flamethrower leaves dramatic curving fire plumes with zero opaque backing sheet.
    /// Automatically silences/disables any legacy ParticleSystem attached on prefab children.
    /// </summary>
    public class FlamethrowerConeVfx : MonoBehaviour
    {
        [Header("Cone Fire Settings (ปรับแต่งใน Inspector ได้ทันที)")]
        [SerializeField] private float coneAngle = 20f;
        [SerializeField] private float coneRadius = 0.12f;
        [SerializeField] private float flameSpeed = 11.5f;
        [SerializeField] private float flameLifetime = 0.45f;
        [SerializeField] private float emissionRate = 40f;
        [SerializeField] private float startSize = 0.56f;
        [SerializeField] private bool enableLight = true;
        [SerializeField] private float lightIntensity = 3.2f;
        [SerializeField] private float lightRange = 6.5f;

        private const string PuffShaderName = "Custom/StylizedInkBurst";
        private const string FlameTexKey = "Image/VFX/VFX_StylizedFlame";
        private const int PrewarmPuffCount = 40;
        private const int MaxPuffPoolSize = 80;

        // Shader property IDs
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropInkColor = Shader.PropertyToID("_InkColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropInkStrength = Shader.PropertyToID("_InkStrength");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");

        // Shared static mesh/material (1 material -> SRP Batcher friendly, 0 leaks)
        private static Mesh s_puffQuadMesh;
        private static Material s_sharedPuffMaterial;
        private static Texture2D s_sharedFlameTexture;
        private static Camera s_cachedCam;

        // Global zero-GC pool for billowing 2D stylized flame puffs (shared across all players & fireballs)
        private static readonly Queue<StylizedFlamePuff> s_puffPool = new Queue<StylizedFlamePuff>(MaxPuffPoolSize);
        private static readonly List<StylizedFlamePuff> s_activePuffs = new List<StylizedFlamePuff>(MaxPuffPoolSize);
        private static Transform s_puffPoolRoot;

        private Light _flameLight;
        private bool _isFiring = false;
        private bool _isConfigured = false;
        private float _lightFade = 0f;
        private float _puffEmitAccumulator = 0f;
        private float _seedOffset = 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_puffPool.Clear();
            s_activePuffs.Clear();
            s_puffPoolRoot = null;
            s_puffQuadMesh = null;
            s_sharedPuffMaterial = null;
            s_sharedFlameTexture = null;
            s_cachedCam = null;
        }

        /// <summary>
        /// Pre-allocates pooled 2D stylized flame puffs & shared mesh/material during ObjectPoolManager initialization.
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
            _lightFade = 0f;
            _puffEmitAccumulator = 0f;
            if (_flameLight != null) _flameLight.enabled = false;
        }

        public void EnsureConfigured()
        {
            if (_isConfigured) return;

            // Silence and disable any legacy ParticleSystem or old jet backing mesh on this object/children
            DisableLegacyVisuals();
            EnsureSharedAssets();

            if (enableLight)
            {
                _flameLight = GetComponentInChildren<Light>(true);
                if (_flameLight == null)
                {
                    GameObject lightGo = new GameObject("FlameLight");
                    lightGo.transform.SetParent(transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 0.1f, 1.2f);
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

            if (firing && !wasFiring && Application.isPlaying)
            {
                // Instant ignition burst at nozzle so tap-firing feels punchy
                EmitConePuff();
                _puffEmitAccumulator = 0f;
            }
            else if (!firing && immediate)
            {
                _lightFade = 0f;
                _puffEmitAccumulator = 0f;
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
                _lightFade = Mathf.MoveTowards(_lightFade, 1f, dt * 12f);

                float rate = Mathf.Clamp(emissionRate, 24f, 44f);
                _puffEmitAccumulator += dt * rate;
                int maxSpawnsThisFrame = 4;
                while (_puffEmitAccumulator >= 1f && maxSpawnsThisFrame-- > 0)
                {
                    _puffEmitAccumulator -= 1f;
                    EmitConePuff();
                }
            }
            else
            {
                _lightFade = Mathf.MoveTowards(_lightFade, 0f, dt * 6.5f);
                _puffEmitAccumulator = 0f;
            }

            if (_flameLight != null)
            {
                bool showLight = enableLight && _lightFade > 0.02f;
                if (_flameLight.enabled != showLight) _flameLight.enabled = showLight;
                if (showLight)
                {
                    float noise = 0.85f + Mathf.PerlinNoise(Time.time * 18f + _seedOffset, 0.5f) * 0.35f;
                    _flameLight.intensity = lightIntensity * _lightFade * noise;
                }
            }
        }

        private void EmitConePuff()
        {
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();

            float halfAngle = Mathf.Clamp(coneAngle, 6f, 40f);
            float yawOffset = Random.Range(-halfAngle, halfAngle);
            Vector3 dir = Quaternion.Euler(0f, yawOffset, 0f) * fwd;

            float spd = flameSpeed * Random.Range(0.84f, 1.18f);
            Vector3 vel = dir * spd + Vector3.up * Random.Range(0.18f, 0.60f);

            float lateralJitter = Random.Range(-coneRadius, coneRadius);
            Vector3 spawnPos = transform.position + transform.right * lateralJitter + fwd * Random.Range(0.04f, 0.22f);

            float s0 = Mathf.Max(0.48f, startSize) * Random.Range(0.78f, 1.10f);
            float s1 = s0 * Random.Range(2.25f, 2.95f);
            float life = Mathf.Max(0.22f, flameLifetime) * Random.Range(0.78f, 1.08f);

            SpawnFlamePuff(spawnPos, vel, s0, s1, life, emission: 1.85f);
        }

        /// <summary>
        /// Spawns a single world-space pooled 2D stylized black-ink flame puff (used by both FlamethrowerConeVfx & FlamethrowerFireballVfx).
        /// </summary>
        public static void SpawnFlamePuff(
            Vector3 worldPos,
            Vector3 initialVelocity,
            float startScale,
            float endScale,
            float lifetime,
            float emission = 1.85f)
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
                emission: emission);
        }

        // =========================================================================
        //  Pooled 2D Stylized Flame Puff Lifecycle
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
                float emission)
            {
                _velocity = velocity;
                _elapsed = 0f;
                _lifetime = Mathf.Max(0.12f, lifetime);
                _startScale = startScale;
                _endScale = endScale;
                _rollDeg = rollDeg;
                _rollSpeedDeg = rollSpeedDeg;
                _emission = emission;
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

                float drag = Mathf.Exp(-2.2f * dt);
                _velocity.x *= drag;
                _velocity.z *= drag;
                _velocity.y = Mathf.Min(_velocity.y + 0.85f * dt, 1.45f);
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
                if (t < 0.30f)
                {
                    glow = Color.Lerp(ColGold, ColOrange, t / 0.30f);
                }
                else if (t < 0.72f)
                {
                    glow = Color.Lerp(ColOrange, ColCrimson, (t - 0.30f) / 0.42f);
                }
                else
                {
                    glow = Color.Lerp(ColCrimson, ColEmber, (t - 0.72f) / 0.28f);
                }

                Color core = Color.Lerp(CoreHot, CoreWarm, Mathf.Clamp01(t * 1.35f));
                float fadeIn = Mathf.Clamp01(t / 0.08f);
                float emission = _emission * Mathf.Lerp(1.10f, 0.72f, t);

                _mpb.SetColor(PropInkColor, InkBlack);
                _mpb.SetColor(PropGlowColor, glow);
                _mpb.SetColor(PropCoreColor, core);
                _mpb.SetFloat(PropEmissionStrength, emission);
                _mpb.SetFloat(PropInkStrength, 1f);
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
        //  Shared Quad Mesh, Texture & Material
        // =========================================================================

        private static void EnsureSharedAssets()
        {
            if (s_puffQuadMesh == null)
            {
                s_puffQuadMesh = BuildCenteredQuadMesh();
            }

            if (s_sharedFlameTexture == null)
            {
                s_sharedFlameTexture = LoadFlameTexture();
            }

            if (s_sharedPuffMaterial == null)
            {
                Shader puffShader = Shader.Find(PuffShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (puffShader != null)
                {
                    s_sharedPuffMaterial = new Material(puffShader) { name = "Mat_StylizedFlamePuff_Shared" };
                    if (s_sharedFlameTexture != null)
                    {
                        s_sharedPuffMaterial.SetTexture(PropMainTex, s_sharedFlameTexture);
                    }
                }
            }
        }

        private static Texture2D LoadFlameTexture()
        {
            Texture2D tex = AddressableManager.LoadAsset<Texture2D>(FlameTexKey);
            if (tex != null) return tex;

            tex = Resources.Load<Texture2D>("VFX_StylizedFlame");
            if (tex != null) return tex;

#if UNITY_EDITOR
            tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Resources_Addressable/Image/VFX/VFX_StylizedFlame.png");
            if (tex != null) return tex;
#endif
            return BuildFallbackStylizedFlameTexture();
        }

        private static Texture2D BuildFallbackStylizedFlameTexture()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_StylizedFlame_Fallback",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float angle = Mathf.Atan2(dy, dx);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float swirl = Mathf.Sin(angle * 6f + dist * 4.5f) * 0.14f + Mathf.Cos(angle * 3f - dist * 2.5f) * 0.08f;
                    float radius = 0.78f + swirl;

                    if (dist > radius)
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                    else if (dist > radius - 0.10f)
                    {
                        pixels[y * size + x] = new Color(0.02f, 0.015f, 0.02f, 1f);
                    }
                    else
                    {
                        float heat = Mathf.Clamp01(1f - dist / (radius - 0.10f));
                        Color col = heat > 0.58f
                            ? Color.Lerp(new Color(1f, 0.72f, 0.12f, 1f), new Color(1f, 0.99f, 0.88f, 1f), (heat - 0.58f) / 0.42f)
                            : Color.Lerp(new Color(0.95f, 0.25f, 0.04f, 1f), new Color(1f, 0.72f, 0.12f, 1f), heat / 0.58f);
                        pixels[y * size + x] = col;
                    }
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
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
            float dist = flameSpeed * flameLifetime;
            Vector3 origin = transform.position;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;
            float endRadius = Mathf.Tan(coneAngle * Mathf.Deg2Rad) * dist + coneRadius;

            Gizmos.DrawLine(origin, origin + fwd * dist + right * endRadius);
            Gizmos.DrawLine(origin, origin + fwd * dist - right * endRadius);
            Gizmos.DrawLine(origin, origin + fwd * dist + up * endRadius);
            Gizmos.DrawLine(origin, origin + fwd * dist - up * endRadius);
            Gizmos.DrawWireSphere(origin + fwd * dist, endRadius * 0.5f);
        }
    }
}
