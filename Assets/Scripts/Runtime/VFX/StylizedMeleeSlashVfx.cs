using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// Zero-GC pooled 2D Stylized Black-Ink & Gold Anime Melee Slash VFX.
    /// Renders a single lightweight curved ribbon mesh (64 tris, 1 draw call, 0 lights, 0 ParticleSystems)
    /// driven by Custom/StylizedInkSlash shader + VFX_InkSlash_BrushStrip texture in Image/VFX.
    /// </summary>
    public class StylizedMeleeSlashVfx : MonoBehaviour
    {
        private const string ShaderName = "Custom/StylizedInkSlash";
        private const string BrushStripAddressableKey = "Image/VFX/VFX_InkSlash_BrushStrip";
        private const int PoolPrewarmCount = 8;
        private const int MaxPoolSize = 16;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropInkColor = Shader.PropertyToID("_InkColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropFlipU = Shader.PropertyToID("_FlipU");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");

        private static readonly Queue<StylizedMeleeSlashVfx> s_pool = new Queue<StylizedMeleeSlashVfx>(MaxPoolSize);
        private static readonly List<StylizedMeleeSlashVfx> s_active = new List<StylizedMeleeSlashVfx>(MaxPoolSize);
        private static Transform s_poolRoot;
        private static Mesh s_sharedArcMesh;
        private static Material s_sharedMaterial;
        private static Texture2D s_sharedBrushTex;
        private static bool s_triedAddressableLoad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_pool.Clear();
            s_active.Clear();
            s_poolRoot = null;
            s_sharedArcMesh = null;
            s_sharedMaterial = null;
            s_sharedBrushTex = null;
            s_triedAddressableLoad = false;
        }

        /// <summary>
        /// Pre-allocates pooled 2D melee slash ribbons under a clean scene container so the first swing
        /// or Whirlwind activation causes zero runtime allocation spikes.
        /// </summary>
        public static void Prewarm(int count = PoolPrewarmCount)
        {
            EnsureSharedAssets();
            if (s_sharedMaterial == null || s_sharedArcMesh == null) return;
            EnsurePoolRoot();

            int target = Mathf.Clamp(count, 0, MaxPoolSize);
            int totalExisting = s_pool.Count + s_active.Count;
            for (int i = totalExisting; i < target; i++)
            {
                StylizedMeleeSlashVfx item = CreateInstance();
                item.gameObject.SetActive(false);
                s_pool.Enqueue(item);
            }
        }

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private MaterialPropertyBlock _mpb;

        private Transform _followTarget;
        private Vector3 _basePosition;
        private Vector3 _forwardOffsetVec;
        private float _heightOffset;
        private Quaternion _baseRotation;
        private float _spinTotalDeg;
        private float _duration;
        private float _elapsed;
        private bool _isPlaying;

        /// <summary>
        /// Spawns a pooled stylized black-ink & glowing-core melee slash arc synced to the attack state & weapon.
        /// </summary>
        public static StylizedMeleeSlashVfx SpawnForMelee(
            Transform owner,
            string animStateName,
            string weaponName,
            Vector3 flatAimDir,
            float radius,
            float rollZDeg,
            float verticalOffset,
            float maxAttackInterval = 0.5f)
        {
            StylizedMeleeSlashVfx vfx = Acquire();
            if (vfx == null) return null;

            Vector3 dir = flatAimDir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = owner != null ? owner.forward : Vector3.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            ResolveStyle(animStateName, weaponName, rollZDeg,
                out Color inkCol, out Color glowCol, out Color coreCol,
                out float emission, out float radiusMult, out float duration,
                out bool flipDirection, out float tiltPitchDeg, out float tiltRollDeg, out float spinDeg);

            duration = Mathf.Clamp(duration, 0.14f, Mathf.Max(0.18f, maxAttackInterval * 0.92f));
            float finalRadius = Mathf.Clamp(radius * radiusMult, 1.05f, 3.6f);

            // Slight tilt toward top-down camera for dramatic 3D readability while wrapping smoothly around the player
            Quaternion aimRot = Quaternion.LookRotation(dir, Vector3.up);
            Quaternion tiltRot = Quaternion.Euler(tiltPitchDeg, 0f, tiltRollDeg);

            vfx.Play(
                owner: owner,
                fallbackPos: owner != null ? owner.position : Vector3.zero,
                forwardOffset: dir * 0.15f,
                heightOffset: Mathf.Clamp(verticalOffset + 0.58f, 0.55f, 1.15f),
                baseRotation: aimRot * tiltRot,
                radius: finalRadius,
                spinTotalDeg: flipDirection ? -spinDeg : spinDeg,
                duration: duration,
                flipU: flipDirection,
                inkColor: inkCol,
                glowColor: glowCol,
                coreColor: coreCol,
                emissionStrength: emission);

            return vfx;
        }

        /// <summary>
        /// Spawns a dramatic dual-arc 360° stylized black-ink & glowing gold/crimson whirlwind slash
        /// around the spinning character (for Rebel's Cyclone Whirlwind Shift Skill).
        /// </summary>
        public static void SpawnWhirlwindPulse(Transform owner, float radius, float startYawDeg, float duration = 0.28f)
        {
            if (owner == null) return;

            Color inkCol = new Color(0.02f, 0.015f, 0.03f, 1f);
            Color primaryGlow = new Color(1.00f, 0.68f, 0.14f, 1f);   // Reference Gold-White
            Color secondaryGlow = new Color(1.00f, 0.30f, 0.22f, 1f); // Rebel Crimson-Orange accent
            Color coreCol = new Color(1.00f, 0.98f, 0.88f, 1f);

            float outerR = Mathf.Clamp(radius * 1.02f, 1.5f, 3.8f);
            float innerR = outerR * 0.86f;

            // Primary outer sweeping arc
            StylizedMeleeSlashVfx v1 = Acquire();
            if (v1 != null)
            {
                v1.Play(
                    owner: owner,
                    fallbackPos: owner.position,
                    forwardOffset: Vector3.zero,
                    heightOffset: 0.72f,
                    baseRotation: Quaternion.Euler(6f, startYawDeg, 0f),
                    radius: outerR,
                    spinTotalDeg: 155f,
                    duration: duration,
                    flipU: false,
                    inkColor: inkCol,
                    glowColor: primaryGlow,
                    coreColor: coreCol,
                    emissionStrength: 1.85f);
            }

            // Counter-balanced opposing arc (+180° yaw, slight opposite tilt) for full 360° anime whirlwind feel
            StylizedMeleeSlashVfx v2 = Acquire();
            if (v2 != null)
            {
                v2.Play(
                    owner: owner,
                    fallbackPos: owner.position,
                    forwardOffset: Vector3.zero,
                    heightOffset: 0.56f,
                    baseRotation: Quaternion.Euler(-6f, startYawDeg + 180f, 0f),
                    radius: innerR,
                    spinTotalDeg: 155f,
                    duration: duration * 0.94f,
                    flipU: false,
                    inkColor: inkCol,
                    glowColor: secondaryGlow,
                    coreColor: coreCol,
                    emissionStrength: 1.70f);
            }
        }

        private static void ResolveStyle(
            string animStateName,
            string weaponName,
            float profileRollZDeg,
            out Color inkColor,
            out Color glowColor,
            out Color coreColor,
            out float emission,
            out float radiusMult,
            out float duration,
            out bool flipDirection,
            out float tiltPitchDeg,
            out float tiltRollDeg,
            out float spinDeg)
        {
            string w = (weaponName ?? "").ToLowerInvariant();
            string s = (animStateName ?? "").ToLowerInvariant();

            // Default: Reference Style — Jet-Black Ink Outline/Streaks + Blazing Golden-White Core!
            inkColor = new Color(0.02f, 0.015f, 0.03f, 1f);
            glowColor = new Color(1.00f, 0.68f, 0.14f, 1f);
            coreColor = new Color(1.00f, 0.98f, 0.88f, 1f);
            emission = 1.65f;
            radiusMult = 1.08f;
            duration = 0.24f;
            tiltPitchDeg = 8f;
            tiltRollDeg = 0f;
            spinDeg = 34f;

            // Alternate Left->Right vs Right->Left based on combo step / roll profile
            flipDirection = s == "slash2" || s == "melee_katana" || (Mathf.Abs(profileRollZDeg) < 45f);

            if (w.Contains("katana") || s == "melee_katana")
            {
                radiusMult = 1.25f;
                duration = 0.25f;
                emission = 1.85f;
                tiltRollDeg = -10f;
                spinDeg = 46f;
            }
            else if (w.Contains("axe") || s == "melee_fireaxe")
            {
                glowColor = new Color(1.00f, 0.34f, 0.12f, 1f);
                coreColor = new Color(1.00f, 0.90f, 0.65f, 1f);
                radiusMult = 1.20f;
                duration = 0.28f;
                emission = 1.80f;
                flipDirection = true; // Matches Fire Axe Right -> Left swing animation
                tiltRollDeg = -12f;
                spinDeg = 42f;
            }
            else if (w.Contains("hammer") || s == "melee_sledgehammer")
            {
                glowColor = new Color(1.00f, 0.45f, 0.10f, 1f);
                coreColor = new Color(1.00f, 0.92f, 0.72f, 1f);
                radiusMult = 1.22f;
                duration = 0.30f;
                tiltPitchDeg = 14f;
                tiltRollDeg = 22f;
                spinDeg = 38f;
            }
            else if (w.Contains("baton") || w.Contains("stun") || s == "melee_stunbaton")
            {
                glowColor = new Color(0.18f, 0.82f, 1.00f, 1f);
                coreColor = new Color(0.90f, 0.98f, 1.00f, 1f);
                radiusMult = 1.05f;
                duration = 0.22f;
                emission = 1.90f;
                tiltRollDeg = -14f;
                spinDeg = 36f;
            }
            else if (w.Contains("knife") || s == "melee_knife")
            {
                radiusMult = 0.95f;
                duration = 0.18f;
                tiltRollDeg = flipDirection ? 14f : -14f;
                spinDeg = 32f;
            }
            else if (w.Contains("machete") || s == "melee_machete")
            {
                radiusMult = 1.12f;
                duration = 0.23f;
                tiltRollDeg = -15f;
                spinDeg = 40f;
            }
            else if (w.Contains("spear") || s == "melee_survivalspear")
            {
                radiusMult = 1.18f;
                duration = 0.20f;
                tiltRollDeg = 8f;
                spinDeg = 24f;
            }
            else if (s == "slash2")
            {
                tiltRollDeg = 14f;
                spinDeg = 38f;
            }
            else if (s == "slash3")
            {
                radiusMult = 1.22f;
                duration = 0.27f;
                tiltRollDeg = -18f;
                spinDeg = 48f;
            }
        }

        private static void EnsurePoolRoot()
        {
            if (s_poolRoot != null) return;

            s_pool.Clear();
            s_active.Clear();

            GameObject root = new GameObject("[Pool] StylizedMeleeSlashVfx");
            s_poolRoot = root.transform;
        }

        private static StylizedMeleeSlashVfx Acquire()
        {
            EnsureSharedAssets();
            if (s_sharedMaterial == null || s_sharedArcMesh == null) return null;
            EnsurePoolRoot();

            while (s_pool.Count > 0)
            {
                StylizedMeleeSlashVfx candidate = s_pool.Dequeue();
                if (candidate != null)
                {
                    candidate.gameObject.SetActive(true);
                    s_active.Add(candidate);
                    return candidate;
                }
            }

            // Hard cap reached: recycle oldest active slash (zero alloc, zero Destroy)
            if (s_active.Count >= MaxPoolSize)
            {
                for (int i = 0; i < s_active.Count; i++)
                {
                    StylizedMeleeSlashVfx oldest = s_active[i];
                    if (oldest != null)
                    {
                        s_active.RemoveAt(i);
                        s_active.Add(oldest);
                        oldest.gameObject.SetActive(true);
                        return oldest;
                    }
                    s_active.RemoveAt(i);
                    i--;
                }
            }

            StylizedMeleeSlashVfx created = CreateInstance();
            s_active.Add(created);
            return created;
        }

        private static StylizedMeleeSlashVfx CreateInstance()
        {
            GameObject go = new GameObject("StylizedInkSlashVfx");
            if (s_poolRoot != null) go.transform.SetParent(s_poolRoot, false);
            StylizedMeleeSlashVfx comp = go.AddComponent<StylizedMeleeSlashVfx>();
            comp.InitComponents();
            return comp;
        }

        private void InitComponents()
        {
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshFilter.sharedMesh = s_sharedArcMesh;

            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = s_sharedMaterial;
            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            _meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _mpb = new MaterialPropertyBlock();
        }

        private void Play(
            Transform owner,
            Vector3 fallbackPos,
            Vector3 forwardOffset,
            float heightOffset,
            Quaternion baseRotation,
            float radius,
            float spinTotalDeg,
            float duration,
            bool flipU,
            Color inkColor,
            Color glowColor,
            Color coreColor,
            float emissionStrength)
        {
            _followTarget = owner;
            _basePosition = fallbackPos;
            _forwardOffsetVec = forwardOffset;
            _heightOffset = heightOffset;
            _baseRotation = baseRotation;
            _spinTotalDeg = spinTotalDeg;
            _duration = Mathf.Max(0.10f, duration);
            _elapsed = 0f;
            _isPlaying = true;

            transform.position = (_followTarget != null ? _followTarget.position : _basePosition) + _forwardOffsetVec + Vector3.up * _heightOffset;
            transform.rotation = _baseRotation;
            transform.localScale = new Vector3(radius, 1f, radius);

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.SetColor(PropInkColor, inkColor);
            _mpb.SetColor(PropGlowColor, glowColor);
            _mpb.SetColor(PropCoreColor, coreColor);
            _mpb.SetFloat(PropEmissionStrength, emissionStrength);
            _mpb.SetFloat(PropFlipU, flipU ? 1f : 0f);
            _mpb.SetFloat(PropProgress, 0f);
            _mpb.SetFloat(PropOpacity, 1f);
            _meshRenderer.SetPropertyBlock(_mpb);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            // Track swinging character cleanly so arc wraps around player like reference
            Vector3 anchor = _followTarget != null ? _followTarget.position : _basePosition;
            transform.position = anchor + _forwardOffsetVec + Vector3.up * _heightOffset;

            // Ease-out angular follow-through spin
            float eased = 1f - (1f - t) * (1f - t);
            transform.rotation = _baseRotation * Quaternion.Euler(0f, _spinTotalDeg * eased, 0f);

            _mpb.SetFloat(PropProgress, t);
            _meshRenderer.SetPropertyBlock(_mpb);

            if (_elapsed >= _duration)
            {
                ReturnToPool();
            }
        }

        private void ReturnToPool()
        {
            _isPlaying = false;
            _followTarget = null;
            s_active.Remove(this);
            gameObject.SetActive(false);
            if (s_poolRoot != null && s_pool.Count < MaxPoolSize)
            {
                s_pool.Enqueue(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            s_active.Remove(this);
        }

        // =========================================================================
        //  Shared Curved Arc Ribbon Mesh & Ink-Brush Texture Setup (Zero Per-Swing Alloc)
        // =========================================================================

        private static void EnsureSharedAssets()
        {
            if (s_sharedArcMesh == null)
            {
                s_sharedArcMesh = BuildCurvedSlashArcMesh(segments: 32, arcDegrees: 245f, innerRadius: 0.30f, outerRadius: 1.00f);
            }

            if (s_sharedBrushTex == null && !s_triedAddressableLoad)
            {
                s_triedAddressableLoad = true;
                s_sharedBrushTex = AddressableManager.LoadAsset<Texture2D>(BrushStripAddressableKey);
                if (s_sharedBrushTex == null)
                {
                    s_sharedBrushTex = Resources.Load<Texture2D>("VFX_InkSlash_BrushStrip");
                }
#if UNITY_EDITOR
                if (s_sharedBrushTex == null)
                {
                    s_sharedBrushTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                        "Assets/Resources_Addressable/Image/VFX/VFX_InkSlash_BrushStrip.png");
                }
#endif
                if (s_sharedBrushTex == null)
                {
                    s_sharedBrushTex = BuildFallbackBrushStripTexture();
                }
            }

            if (s_sharedMaterial == null)
            {
                Shader sh = Shader.Find(ShaderName);
                if (sh == null)
                {
                    sh = Shader.Find("Universal Render Pipeline/Unlit");
                }
                if (sh != null)
                {
                    s_sharedMaterial = new Material(sh) { name = "Mat_StylizedInkSlash_Shared" };
                    if (s_sharedBrushTex != null)
                    {
                        s_sharedMaterial.SetTexture(PropMainTex, s_sharedBrushTex);
                    }
                }
            }
            else if (s_sharedBrushTex != null && s_sharedMaterial.GetTexture(PropMainTex) != s_sharedBrushTex)
            {
                s_sharedMaterial.SetTexture(PropMainTex, s_sharedBrushTex);
            }
        }

        /// <summary>
        /// Builds a flat horizontal curved crescent ribbon centered at origin (0,0,0) facing +Z forward.
        /// u = 0..1 sweeps from Left (-arc/2) -> Front (+Z) -> Right (+arc/2).
        /// v = 0 (inner edge) .. 1 (outer razor blade edge).
        /// </summary>
        private static Mesh BuildCurvedSlashArcMesh(int segments, float arcDegrees, float innerRadius, float outerRadius)
        {
            int vertCount = (segments + 1) * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segments * 6];

            float halfArcRad = arcDegrees * 0.5f * Mathf.Deg2Rad;

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float angle = Mathf.Lerp(-halfArcRad, halfArcRad, u);
                float sinA = Mathf.Sin(angle);
                float cosA = Mathf.Cos(angle);

                // Slight subtle wave along Y for dynamic anime depth
                float yLift = Mathf.Sin(u * Mathf.PI) * 0.04f;

                int vi = i * 2;
                verts[vi] = new Vector3(sinA * innerRadius, yLift, cosA * innerRadius);
                verts[vi + 1] = new Vector3(sinA * outerRadius, yLift, cosA * outerRadius);

                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);

                if (i < segments)
                {
                    int ti = i * 6;
                    tris[ti + 0] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 2;

                    tris[ti + 3] = vi + 2;
                    tris[ti + 4] = vi + 1;
                    tris[ti + 5] = vi + 3;
                }
            }

            Mesh mesh = new Mesh { name = "StylizedInkSlashArcMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float SmoothRemap(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Procedural fallback identical to VFX_InkSlash_BrushStrip.png so the effect works immediately
        /// even before the PNG is registered in an Addressables group.
        /// </summary>
        private static Texture2D BuildFallbackBrushStripTexture()
        {
            const int w = 256;
            const int h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Fallback_InkSlash_BrushStrip",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float n1 = Mathf.PerlinNoise(u * 6.5f + 1.3f, v * 36.0f + 3.1f);
                    float n2 = Mathf.PerlinNoise(u * 3.5f + 7.4f, v * 16.0f + 1.7f);
                    float brush = n1 * 0.6f + n2 * 0.4f;

                    float headFade = SmoothRemap(1f, 0.91f, u);
                    float tailFade = SmoothRemap(0.02f, 0.48f, u);
                    float arcEnv = headFade * Mathf.Pow(tailFade, 0.72f);

                    float outerInk = SmoothRemap(0.995f, 0.955f, v) * SmoothRemap(0.845f, 0.915f, v) * SmoothRemap(0.05f, 0.24f, u) * headFade;
                    float coreBand = SmoothRemap(0.935f, 0.875f, v) * SmoothRemap(0.56f, 0.82f, v);
                    float coreMask = Mathf.Clamp01(coreBand * SmoothRemap(0.24f, 0.62f, brush + (v - 0.65f) * 1.1f + (u - 0.45f) * 0.55f) * arcEnv * 1.35f);
                    float hotLine = SmoothRemap(0.915f, 0.875f, v) * SmoothRemap(0.79f, 0.865f, v) * SmoothRemap(0.18f, 0.55f, u) * headFade;
                    coreMask = Mathf.Clamp01(coreMask + hotLine * 0.85f);

                    float innerBand = SmoothRemap(0.93f, 0.76f, v) * SmoothRemap(0.05f, 0.52f, v);
                    float inkThr = 0.44f - v * 0.22f - u * 0.14f;
                    float innerInk = innerBand * SmoothRemap(inkThr, inkThr + 0.19f, brush) * SmoothRemap(0.03f, 0.35f, u) * headFade * 0.92f;

                    float inkMask = Mathf.Clamp01(Mathf.Max(outerInk, innerInk));
                    float alpha = Mathf.Clamp01(Mathf.Max(outerInk, Mathf.Max(coreMask, innerInk * 0.92f)));

                    pixels[y * w + x] = new Color32(
                        (byte)(coreMask * 255f),
                        (byte)(inkMask * 255f),
                        (byte)(Mathf.Clamp01(brush * 1.15f) * 255f),
                        (byte)(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
