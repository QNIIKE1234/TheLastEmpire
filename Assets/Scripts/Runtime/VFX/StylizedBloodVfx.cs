using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    public enum BloodVfxStyle : byte
    {
        None = 0,
        CrimsonRed = 1,
        AlienAcidGreen = 2,
        RobotOilSpark = 3
    }

    /// <summary>
    /// Zero-GC pooled 2D Stylized Black-Ink Blood VFX (Impact Splash, Flying Droplets & Ground Blood Puddles).
    /// Completely replaces legacy ParticleSystem blood prefabs (Water_blast_Red / Water_blast_green) with
    /// crisp comic/anime ink-outlined 2D quads (1 shared Material per texture, 0 lights, 0 shadows, 0 GC).
    /// Respects SettingManager.BloodGore and supports Host <-> Client Co-op replication.
    /// </summary>
    public class StylizedBloodVfx : MonoBehaviour
    {
        private enum BloodKind
        {
            SplashBillboard,
            FlyingDroplet,
            GroundPool
        }

        private const string ShaderName = "Custom/StylizedInkBurst";
        private const string SplashTexKey = "Image/VFX/VFX_InkBloodSplash";
        private const string PoolTexKey = "Image/VFX/VFX_InkBloodPool";
        private const int PrewarmSplashCount = 28;
        private const int MaxSplashPoolSize = 64;
        private const int PrewarmGroundPoolCount = 16;
        private const int MaxGroundPoolSize = 36;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropInkColor = Shader.PropertyToID("_InkColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropInkStrength = Shader.PropertyToID("_InkStrength");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");

        private static readonly Queue<StylizedBloodVfx> s_splashPool = new Queue<StylizedBloodVfx>(MaxSplashPoolSize);
        private static readonly List<StylizedBloodVfx> s_activeSplashes = new List<StylizedBloodVfx>(MaxSplashPoolSize);

        private static readonly Queue<StylizedBloodVfx> s_groundPool = new Queue<StylizedBloodVfx>(MaxGroundPoolSize);
        private static readonly List<StylizedBloodVfx> s_activeGroundPools = new List<StylizedBloodVfx>(MaxGroundPoolSize);

        private static Transform s_poolRoot;
        private static Mesh s_quadMesh;
        private static Material s_splashMat;
        private static Material s_groundPoolMat;
        private static Camera s_cachedCam;

        private MeshFilter _mf;
        private MeshRenderer _mr;
        private MaterialPropertyBlock _mpb;

        private BloodKind _kind;
        private Vector3 _velocity;
        private float _elapsed;
        private float _duration;
        private float _holdDuration;
        private float _startScale;
        private float _peakScale;
        private float _endScale;
        private float _rollDeg;
        private float _rollSpeedDeg;
        private bool _isPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_splashPool.Clear();
            s_activeSplashes.Clear();
            s_groundPool.Clear();
            s_activeGroundPools.Clear();
            s_poolRoot = null;
            s_quadMesh = null;
            s_splashMat = null;
            s_groundPoolMat = null;
            s_cachedCam = null;
        }

        /// <summary>
        /// Pre-allocates pooled black-ink blood splashes & ground puddle decals during ObjectPoolManager initialization.
        /// </summary>
        public static void Prewarm(int splashCount = PrewarmSplashCount, int groundCount = PrewarmGroundPoolCount)
        {
            EnsureSharedAssets();
            EnsurePoolRoot();

            int targetSplash = Mathf.Clamp(splashCount, 0, MaxSplashPoolSize);
            int existingSplash = s_splashPool.Count + s_activeSplashes.Count;
            for (int i = existingSplash; i < targetSplash; i++)
            {
                StylizedBloodVfx item = CreateInstance("StylizedInkBloodSplash");
                item.gameObject.SetActive(false);
                s_splashPool.Enqueue(item);
            }

            int targetGround = Mathf.Clamp(groundCount, 0, MaxGroundPoolSize);
            int existingGround = s_groundPool.Count + s_activeGroundPools.Count;
            for (int i = existingGround; i < targetGround; i++)
            {
                StylizedBloodVfx item = CreateInstance("StylizedInkBloodPool");
                item.gameObject.SetActive(false);
                s_groundPool.Enqueue(item);
            }
        }

        /// <summary>
        /// Immediately recycles all active floor blood puddles and mid-air blood splashes back into their pools.
        /// Called whenever the player changes stages, enters/exits building interiors or floors, or retries a match.
        /// </summary>
        public static void ClearAllActive()
        {
            for (int i = s_activeGroundPools.Count - 1; i >= 0; i--)
            {
                StylizedBloodVfx pool = s_activeGroundPools[i];
                if (pool != null)
                {
                    pool.ReturnToPool();
                }
                else
                {
                    s_activeGroundPools.RemoveAt(i);
                }
            }
            s_activeGroundPools.Clear();

            for (int i = s_activeSplashes.Count - 1; i >= 0; i--)
            {
                StylizedBloodVfx splash = s_activeSplashes[i];
                if (splash != null)
                {
                    splash.ReturnToPool();
                }
                else
                {
                    s_activeSplashes.RemoveAt(i);
                }
            }
            s_activeSplashes.Clear();
        }

        public static BloodVfxStyle ResolveStyleForTarget(GameObject target, string hitEffectPoolKey)
        {
            if (!string.IsNullOrEmpty(hitEffectPoolKey))
            {
                if (hitEffectPoolKey.IndexOf("Green", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    hitEffectPoolKey.IndexOf("Acid", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return BloodVfxStyle.AlienAcidGreen;
                }
                if (hitEffectPoolKey.IndexOf("Oil", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    hitEffectPoolKey.IndexOf("Spark", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return BloodVfxStyle.RobotOilSpark;
                }
            }

            if (target != null)
            {
                string n = target.name;
                if (n.IndexOf("Alien", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return BloodVfxStyle.AlienAcidGreen;
                }
                if (n.IndexOf("Robot", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return BloodVfxStyle.RobotOilSpark;
                }
            }

            return BloodVfxStyle.CrimsonRed;
        }

        /// <summary>
        /// Spawns a stylized 2D black-ink comic blood splash burst + flying ink droplets (+ optional ground puddle).
        /// </summary>
        public static void SpawnHitSplatter(
            Vector3 worldPos,
            BloodVfxStyle style,
            bool isCrit = false,
            bool isDeath = false)
        {
            if (style == BloodVfxStyle.None) return;
            if (SettingManager.Instance != null && !SettingManager.Instance.BloodGore) return;

            EnsureSharedAssets();
            if (s_splashMat == null) return;

            ResolvePalette(style, out Color inkCol, out Color bodyCol, out Color coreCol, out float emission);

            // 1. Primary camera-facing comic black-ink blood splash burst
            float mainScale = (isDeath ? 1.48f : (isCrit ? 1.28f : 0.92f)) * Random.Range(0.90f, 1.15f);
            StylizedBloodVfx splash = AcquireSplash();
            if (splash != null)
            {
                splash.PlaySplash(
                    mesh: s_quadMesh,
                    mat: s_splashMat,
                    pos: worldPos,
                    startScale: mainScale * 0.36f,
                    peakScale: mainScale * 1.18f,
                    endScale: mainScale * 1.05f,
                    duration: isDeath ? 0.36f : (isCrit ? 0.32f : 0.25f),
                    rollDeg: Random.Range(0f, 360f),
                    rollSpeedDeg: Random.Range(-80f, 80f),
                    inkColor: inkCol,
                    glowColor: bodyCol,
                    coreColor: coreCol,
                    emission: emission);
            }

            // 2. Flying ink-outlined blood droplets arcing outward (0 ParticleSystem, 100% pooled)
            int dropletCount = isDeath ? 4 : (isCrit ? 3 : 2);
            for (int i = 0; i < dropletCount; i++)
            {
                StylizedBloodVfx drop = AcquireSplash();
                if (drop == null) break;

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float horizSpeed = Random.Range(2.2f, isDeath ? 5.6f : 4.2f);
                Vector3 vel = new Vector3(
                    Mathf.Cos(angle) * horizSpeed,
                    Random.Range(1.8f, isDeath ? 4.4f : 3.2f),
                    Mathf.Sin(angle) * horizSpeed);

                float dropScale = Random.Range(0.28f, isCrit || isDeath ? 0.52f : 0.40f);
                drop.PlayDroplet(
                    mesh: s_quadMesh,
                    mat: s_splashMat,
                    pos: worldPos + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.08f, 0.12f), Random.Range(-0.12f, 0.12f)),
                    velocity: vel,
                    startScale: dropScale,
                    endScale: dropScale * 0.45f,
                    duration: Random.Range(0.22f, 0.34f),
                    rollDeg: Random.Range(0f, 360f),
                    rollSpeedDeg: Random.Range(-320f, 320f),
                    inkColor: inkCol,
                    glowColor: bodyCol,
                    coreColor: coreCol,
                    emission: emission);
            }

            // 3. Ground black-ink blood puddle decal (always on death/crit, 45% on normal hit)
            if (isDeath)
            {
                SpawnGroundPool(worldPos, style, scale: Random.Range(1.35f, 1.75f), holdSeconds: 6.5f);
            }
            else if (isCrit)
            {
                SpawnGroundPool(worldPos, style, scale: Random.Range(0.95f, 1.25f), holdSeconds: 5.0f);
            }
            else if (Random.value < 0.45f)
            {
                SpawnGroundPool(worldPos, style, scale: Random.Range(0.65f, 0.92f), holdSeconds: 4.2f);
            }
        }

        /// <summary>
        /// Spawns a flat ground-aligned 2D black-ink comic blood puddle decal that expands, persists, and ink-dissolves cleanly.
        /// </summary>
        public static void SpawnGroundPool(Vector3 worldPos, BloodVfxStyle style, float scale = 1.0f, float holdSeconds = 5.5f)
        {
            if (style == BloodVfxStyle.None) return;
            if (SettingManager.Instance != null && !SettingManager.Instance.BloodGore) return;

            EnsureSharedAssets();
            if (s_groundPoolMat == null) return;

            StylizedBloodVfx pool = AcquireGroundPool();
            if (pool == null) return;

            ResolvePalette(style, out Color inkCol, out Color bodyCol, out Color coreCol, out float emission);

            // Slightly deeper matte tone on the floor so ground puddles don't blow out bloom
            Color floorBody = bodyCol * 0.88f;
            floorBody.a = 1f;
            float groundY = 0.045f + Random.Range(0f, 0.008f);
            Vector3 floorPos = new Vector3(
                worldPos.x + Random.Range(-0.28f, 0.28f),
                groundY,
                worldPos.z + Random.Range(-0.28f, 0.28f));

            pool.PlayGroundPool(
                mesh: s_quadMesh,
                mat: s_groundPoolMat,
                pos: floorPos,
                yawDeg: Random.Range(0f, 360f),
                startScale: scale * 0.28f,
                targetScale: scale,
                holdDuration: Mathf.Clamp(holdSeconds, 2.0f, 10.0f),
                fadeDuration: 1.15f,
                inkColor: inkCol,
                glowColor: floorBody,
                coreColor: coreCol,
                emission: Mathf.Min(1.15f, emission * 0.82f));
        }

        private static void ResolvePalette(
            BloodVfxStyle style,
            out Color inkColor,
            out Color bodyColor,
            out Color coreColor,
            out float emission)
        {
            inkColor = new Color(0.02f, 0.01f, 0.02f, 1f); // Pure bold comic black ink outline

            switch (style)
            {
                case BloodVfxStyle.AlienAcidGreen:
                    bodyColor = new Color(0.24f, 0.90f, 0.16f, 1f); // Vibrant toxic bio-green
                    coreColor = new Color(0.84f, 1.00f, 0.56f, 1f); // Glossy neon-lime highlight
                    emission = 1.45f;
                    break;

                case BloodVfxStyle.RobotOilSpark:
                    bodyColor = new Color(0.18f, 0.22f, 0.28f, 1f); // Dark mechanical oil splatter
                    coreColor = new Color(0.45f, 0.92f, 1.00f, 1f); // Electric cyan spark sheen
                    emission = 1.35f;
                    break;

                case BloodVfxStyle.CrimsonRed:
                default:
                    bodyColor = new Color(0.84f, 0.07f, 0.09f, 1f); // Punchy comic crimson blood
                    coreColor = new Color(1.00f, 0.42f, 0.36f, 1f); // Stylized glossy ruby highlight
                    emission = 1.25f;
                    break;
            }
        }

        // =========================================================================
        //  Pool Management
        // =========================================================================

        private static void EnsurePoolRoot()
        {
            if (s_poolRoot != null) return;

            s_splashPool.Clear();
            s_activeSplashes.Clear();
            s_groundPool.Clear();
            s_activeGroundPools.Clear();

            GameObject root = new GameObject("[Pool] StylizedBloodVfx");
            s_poolRoot = root.transform;
        }

        private static StylizedBloodVfx CreateInstance(string name)
        {
            GameObject go = new GameObject(name);
            if (s_poolRoot != null) go.transform.SetParent(s_poolRoot, false);
            StylizedBloodVfx comp = go.AddComponent<StylizedBloodVfx>();
            comp.InitComponents();
            return comp;
        }

        private static StylizedBloodVfx AcquireSplash()
        {
            EnsureSharedAssets();
            EnsurePoolRoot();

            while (s_splashPool.Count > 0)
            {
                StylizedBloodVfx item = s_splashPool.Dequeue();
                if (item != null)
                {
                    item.gameObject.SetActive(true);
                    s_activeSplashes.Add(item);
                    return item;
                }
            }

            if (s_activeSplashes.Count >= MaxSplashPoolSize)
            {
                for (int i = 0; i < s_activeSplashes.Count; i++)
                {
                    StylizedBloodVfx oldest = s_activeSplashes[i];
                    if (oldest != null)
                    {
                        s_activeSplashes.RemoveAt(i);
                        s_activeSplashes.Add(oldest);
                        oldest.gameObject.SetActive(true);
                        return oldest;
                    }
                    s_activeSplashes.RemoveAt(i);
                    i--;
                }
            }

            StylizedBloodVfx created = CreateInstance("StylizedInkBloodSplash");
            s_activeSplashes.Add(created);
            return created;
        }

        private static StylizedBloodVfx AcquireGroundPool()
        {
            EnsureSharedAssets();
            EnsurePoolRoot();

            while (s_groundPool.Count > 0)
            {
                StylizedBloodVfx item = s_groundPool.Dequeue();
                if (item != null)
                {
                    item.gameObject.SetActive(true);
                    s_activeGroundPools.Add(item);
                    return item;
                }
            }

            if (s_activeGroundPools.Count >= MaxGroundPoolSize)
            {
                for (int i = 0; i < s_activeGroundPools.Count; i++)
                {
                    StylizedBloodVfx oldest = s_activeGroundPools[i];
                    if (oldest != null)
                    {
                        s_activeGroundPools.RemoveAt(i);
                        s_activeGroundPools.Add(oldest);
                        oldest.gameObject.SetActive(true);
                        return oldest;
                    }
                    s_activeGroundPools.RemoveAt(i);
                    i--;
                }
            }

            StylizedBloodVfx created = CreateInstance("StylizedInkBloodPool");
            s_activeGroundPools.Add(created);
            return created;
        }

        private void InitComponents()
        {
            _mf = gameObject.AddComponent<MeshFilter>();
            _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.shadowCastingMode = ShadowCastingMode.Off;
            _mr.receiveShadows = false;
            _mr.lightProbeUsage = LightProbeUsage.Off;
            _mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _mpb = new MaterialPropertyBlock();
        }

        private void PlaySplash(
            Mesh mesh,
            Material mat,
            Vector3 pos,
            float startScale,
            float peakScale,
            float endScale,
            float duration,
            float rollDeg,
            float rollSpeedDeg,
            Color inkColor,
            Color glowColor,
            Color coreColor,
            float emission)
        {
            _kind = BloodKind.SplashBillboard;
            _elapsed = 0f;
            _duration = Mathf.Max(0.10f, duration);
            _holdDuration = 0f;
            _startScale = startScale;
            _peakScale = peakScale;
            _endScale = endScale;
            _rollDeg = rollDeg;
            _rollSpeedDeg = rollSpeedDeg;
            _velocity = Vector3.zero;
            _isPlaying = true;

            _mf.sharedMesh = mesh;
            _mr.sharedMaterial = mat;
            transform.position = pos;
            transform.localScale = Vector3.one * startScale;
            ApplyCameraBillboard();
            ApplyMpb(inkColor, glowColor, coreColor, emission, progress: 0f, opacity: 1f);
        }

        private void PlayDroplet(
            Mesh mesh,
            Material mat,
            Vector3 pos,
            Vector3 velocity,
            float startScale,
            float endScale,
            float duration,
            float rollDeg,
            float rollSpeedDeg,
            Color inkColor,
            Color glowColor,
            Color coreColor,
            float emission)
        {
            _kind = BloodKind.FlyingDroplet;
            _elapsed = 0f;
            _duration = Mathf.Max(0.10f, duration);
            _holdDuration = 0f;
            _startScale = startScale;
            _peakScale = startScale;
            _endScale = endScale;
            _rollDeg = rollDeg;
            _rollSpeedDeg = rollSpeedDeg;
            _velocity = velocity;
            _isPlaying = true;

            _mf.sharedMesh = mesh;
            _mr.sharedMaterial = mat;
            transform.position = pos;
            transform.localScale = Vector3.one * startScale;
            ApplyCameraBillboard();
            ApplyMpb(inkColor, glowColor, coreColor, emission, progress: 0f, opacity: 1f);
        }

        private void PlayGroundPool(
            Mesh mesh,
            Material mat,
            Vector3 pos,
            float yawDeg,
            float startScale,
            float targetScale,
            float holdDuration,
            float fadeDuration,
            Color inkColor,
            Color glowColor,
            Color coreColor,
            float emission)
        {
            _kind = BloodKind.GroundPool;
            _elapsed = 0f;
            _holdDuration = holdDuration;
            _duration = holdDuration + Mathf.Max(0.25f, fadeDuration);
            _startScale = startScale;
            _peakScale = targetScale;
            _endScale = targetScale * 1.04f;
            _rollDeg = 0f;
            _rollSpeedDeg = 0f;
            _velocity = Vector3.zero;
            _isPlaying = true;

            _mf.sharedMesh = mesh;
            _mr.sharedMaterial = mat;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(90f, yawDeg, 0f);
            transform.localScale = Vector3.one * startScale;
            ApplyMpb(inkColor, glowColor, coreColor, emission, progress: 0f, opacity: 0.94f);
        }

        private void ApplyMpb(Color inkColor, Color glowColor, Color coreColor, float emission, float progress, float opacity)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.SetColor(PropInkColor, inkColor);
            _mpb.SetColor(PropGlowColor, glowColor);
            _mpb.SetColor(PropCoreColor, coreColor);
            _mpb.SetFloat(PropEmissionStrength, emission);
            _mpb.SetFloat(PropInkStrength, 0f); // Clean borderless liquid blood (no black outline)
            _mpb.SetFloat(PropProgress, progress);
            _mpb.SetFloat(PropOpacity, opacity);
            _mr.SetPropertyBlock(_mpb);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            float dt = Time.deltaTime;
            _elapsed += dt;

            if (_kind == BloodKind.GroundPool)
            {
                // Pop-spread onto ground quickly in first 0.18s
                if (_elapsed < 0.18f)
                {
                    float k = _elapsed / 0.18f;
                    float eased = 1f - (1f - k) * (1f - k);
                    transform.localScale = Vector3.one * Mathf.Lerp(_startScale, _peakScale, eased);
                }
                else
                {
                    transform.localScale = Vector3.one * _peakScale;
                }

                // Hold solidly, then ink-erode cleanly after _holdDuration
                if (_elapsed > _holdDuration)
                {
                    float fadeDur = Mathf.Max(0.25f, _duration - _holdDuration);
                    float fadeT = Mathf.Clamp01((_elapsed - _holdDuration) / fadeDur);
                    _mpb.SetFloat(PropProgress, fadeT);
                    _mr.SetPropertyBlock(_mpb);
                }

                if (_elapsed >= _duration)
                {
                    ReturnToPool();
                }
                return;
            }

            float t = Mathf.Clamp01(_elapsed / _duration);

            if (_kind == BloodKind.FlyingDroplet)
            {
                _velocity.y -= 13.5f * dt;
                Vector3 nextPos = transform.position + _velocity * dt;
                if (nextPos.y < 0.08f)
                {
                    nextPos.y = 0.08f;
                    _velocity *= 0.3f;
                }
                transform.position = nextPos;
                transform.localScale = Vector3.one * Mathf.Lerp(_startScale, _endScale, t);
            }
            else
            {
                // SplashBillboard: fast punch out then crisp settle
                float scale;
                if (t < 0.26f)
                {
                    float k = t / 0.26f;
                    scale = Mathf.Lerp(_startScale, _peakScale, 1f - (1f - k) * (1f - k));
                }
                else
                {
                    float k = (t - 0.26f) / 0.74f;
                    scale = Mathf.Lerp(_peakScale, _endScale, k);
                }
                transform.localScale = Vector3.one * scale;
            }

            _rollDeg += _rollSpeedDeg * dt;
            ApplyCameraBillboard();

            _mpb.SetFloat(PropProgress, t);
            _mr.SetPropertyBlock(_mpb);

            if (_elapsed >= _duration)
            {
                ReturnToPool();
            }
        }

        private void ApplyCameraBillboard()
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

        private void ReturnToPool()
        {
            _isPlaying = false;
            gameObject.SetActive(false);

            if (_kind == BloodKind.GroundPool)
            {
                s_activeGroundPools.Remove(this);
                if (s_poolRoot != null && s_groundPool.Count < MaxGroundPoolSize)
                {
                    s_groundPool.Enqueue(this);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
            else
            {
                s_activeSplashes.Remove(this);
                if (s_poolRoot != null && s_splashPool.Count < MaxSplashPoolSize)
                {
                    s_splashPool.Enqueue(this);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }

        private void OnDestroy()
        {
            s_activeSplashes.Remove(this);
            s_activeGroundPools.Remove(this);
        }

        // =========================================================================
        //  Shared Quad Mesh & Materials
        // =========================================================================

        private static void EnsureSharedAssets()
        {
            if (s_quadMesh == null)
            {
                s_quadMesh = BuildCenteredQuadMesh();
            }

            if (s_splashMat == null || s_groundPoolMat == null)
            {
                Shader sh = Shader.Find(ShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    if (s_splashMat == null)
                    {
                        Texture2D splashTex = LoadVfxTexture(SplashTexKey, "VFX_InkBloodSplash");
                        s_splashMat = new Material(sh) { name = "Mat_StylizedInkBloodSplash_Shared" };
                        if (splashTex != null) s_splashMat.SetTexture(PropMainTex, splashTex);
                    }

                    if (s_groundPoolMat == null)
                    {
                        Texture2D poolTex = LoadVfxTexture(PoolTexKey, "VFX_InkBloodPool");
                        s_groundPoolMat = new Material(sh) { name = "Mat_StylizedInkBloodPool_Shared" };
                        if (poolTex != null) s_groundPoolMat.SetTexture(PropMainTex, poolTex);
                        // Render ground blood slightly below flying sparks/flashes while cleanly above floor
                        s_groundPoolMat.renderQueue = 3050;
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

        private static Mesh BuildCenteredQuadMesh()
        {
            Mesh m = new Mesh { name = "StylizedInkBloodQuad" };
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
    }
}
