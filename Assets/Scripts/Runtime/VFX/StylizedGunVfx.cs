using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    public enum ExplosionVfxStyle : byte
    {
        Fire = 0,
        AcidBile = 1,
        Electric = 2,
        ShockSlam = 3
    }

    /// <summary>
    /// Zero-GC pooled 2D Stylized Black-Ink & Gold Gun VFX (Muzzle Flash, Hit Impact Burst, Explosion Shockwave).
    /// Preserves existing bullet models & TrailRenderers while replacing heavy ParticleSystems with
    /// crisp 2D comic ink-outlined bursts (1 draw call, 0 lights, 0 shadows, 0 per-shot GC).
    /// </summary>
    public class StylizedGunVfx : MonoBehaviour
    {
        private enum BurstKind
        {
            MuzzleFlash,
            ImpactBillboard,
            GroundShockRing
        }

        private const string ShaderName = "Custom/StylizedInkBurst";
        private const string MuzzleKey = "Image/VFX/VFX_InkMuzzleFlash";
        private const string ImpactKey = "Image/VFX/VFX_InkImpactBurst";
        private const string ShockRingKey = "Image/VFX/VFX_InkShockRing";
        private const string BulletKey = "Image/VFX/VFX_StylizedBullet";
        private const int PrewarmCount = 24;
        private const int MaxPoolSize = 48;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropInkColor = Shader.PropertyToID("_InkColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropInkStrength = Shader.PropertyToID("_InkStrength");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");

        private static readonly Queue<StylizedGunVfx> s_pool = new Queue<StylizedGunVfx>(MaxPoolSize);
        private static readonly List<StylizedGunVfx> s_active = new List<StylizedGunVfx>(MaxPoolSize);
        private static Transform s_poolRoot;

        private static Mesh s_muzzleCrossMesh;
        private static Mesh s_centeredQuadMesh;
        private static Mesh s_bulletCrossMesh;
        private static Material s_muzzleMat;
        private static Material s_impactMat;
        private static Material s_shockRingMat;
        private static Material s_bulletMat;
        private static Texture2D s_transparentFallbackTexture;
        private static bool s_addressablesRefreshSubscribed;
        private static Camera s_cachedCam;

        // Zero-GC cached TrailRenderer gradients per weapon style
        private static Gradient s_trailGold;
        private static Gradient s_trailShotgun;
        private static Gradient s_trailSniper;
        private static Gradient s_trailRocket;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            AddressableManager.OnPreloadCompleted -= RefreshTexturesAfterAddressablesPreload;
            s_addressablesRefreshSubscribed = false;
            s_pool.Clear();
            s_active.Clear();
            s_poolRoot = null;
            s_muzzleCrossMesh = null;
            s_centeredQuadMesh = null;
            s_bulletCrossMesh = null;
            s_muzzleMat = null;
            s_impactMat = null;
            s_shockRingMat = null;
            s_bulletMat = null;
            s_transparentFallbackTexture = null;
            s_cachedCam = null;
            s_trailGold = null;
            s_trailShotgun = null;
            s_trailSniper = null;
            s_trailRocket = null;
        }

        /// <summary>
        /// Pre-allocates pooled 2D gun VFX objects under a clean scene container so the first shot
        /// or shotgun burst causes zero GameObject/Mesh/Material allocation spikes.
        /// </summary>
        public static void Prewarm(int count = PrewarmCount)
        {
            EnsureSharedAssets();
            EnsurePoolRoot();

            int target = Mathf.Clamp(count, 0, MaxPoolSize);
            int totalExisting = s_pool.Count + s_active.Count;
            for (int i = totalExisting; i < target; i++)
            {
                StylizedGunVfx item = CreatePooledInstance();
                item.gameObject.SetActive(false);
                s_pool.Enqueue(item);
            }
        }

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private MaterialPropertyBlock _mpb;

        private BurstKind _kind;
        private float _elapsed;
        private float _duration;
        private float _startScale;
        private float _peakScale;
        private float _endScale;
        private float _billboardRollDeg;
        private bool _isPlaying;

        /// <summary>
        /// Spawns a crisp directional 2D Black-Ink & Gold comic muzzle flash at the gun barrel.
        /// Uses a crossed-quad ribbon anchored at the barrel so it reads clearly from any top-down angle.
        /// </summary>
        public static void SpawnMuzzleFlash(Vector3 barrelPos, Vector3 aimDir, string weaponName, float scaleMultiplier = 1f)
        {
            StylizedGunVfx vfx = Acquire();
            if (vfx == null || s_muzzleMat == null) return;

            Vector3 dir = aimDir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            ResolveWeaponFlashStyle(weaponName, out Color glowCol, out Color coreCol, out float emission, out float baseScale, out float dur);
            float scale = baseScale * Mathf.Max(0.25f, scaleMultiplier) * Random.Range(0.92f, 1.12f);

            // Slight random roll around barrel axis keeps rapid fire dynamic
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-18f, 18f));

            vfx.Play(
                kind: BurstKind.MuzzleFlash,
                mesh: s_muzzleCrossMesh,
                mat: s_muzzleMat,
                pos: barrelPos,
                rot: rot,
                startScale: scale * 0.48f,
                peakScale: scale * 1.12f,
                endScale: scale * 0.92f,
                duration: dur,
                billboardRollDeg: 0f,
                inkColor: new Color(0.02f, 0.015f, 0.03f, 1f),
                glowColor: glowCol,
                coreColor: coreCol,
                emission: emission,
                inkStrength: 0f);
        }

        /// <summary>
        /// Pre-creates the inactive StylizedBulletVfx child mesh/renderer & MaterialPropertyBlock on a pooled Projectile
        /// during ObjectPoolManager initialization so firing causes zero runtime GameObject/Component allocations.
        /// </summary>
        public static void PrewarmBulletVfx(
            Transform projectileRoot,
            ref MeshRenderer cachedRenderer,
            ref MaterialPropertyBlock cachedMpb)
        {
            if (projectileRoot == null) return;

            EnsureSharedAssets();
            EnsureTrailGradients();
            if (s_bulletCrossMesh == null || s_bulletMat == null) return;

            EnsureBulletVfxChild(projectileRoot, ref cachedRenderer, ref cachedMpb);
            if (cachedRenderer != null && cachedRenderer.gameObject.activeSelf)
            {
                cachedRenderer.gameObject.SetActive(false);
            }
        }

        private static void EnsureBulletVfxChild(
            Transform projectileRoot,
            ref MeshRenderer cachedRenderer,
            ref MaterialPropertyBlock cachedMpb)
        {
            if (cachedRenderer == null)
            {
                Transform existing = projectileRoot.Find("StylizedBulletVfx");
                GameObject go;
                if (existing != null)
                {
                    go = existing.gameObject;
                    cachedRenderer = go.GetComponent<MeshRenderer>();
                }
                else
                {
                    go = new GameObject("StylizedBulletVfx");
                    go.transform.SetParent(projectileRoot, false);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;

                    MeshFilter mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = s_bulletCrossMesh;

                    cachedRenderer = go.AddComponent<MeshRenderer>();
                    cachedRenderer.sharedMaterial = s_bulletMat;
                    cachedRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    cachedRenderer.receiveShadows = false;
                    cachedRenderer.lightProbeUsage = LightProbeUsage.Off;
                    cachedRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }

            if (cachedMpb == null)
            {
                cachedMpb = new MaterialPropertyBlock();
            }
        }

        /// <summary>
        /// Configures (and lazily creates once per pooled Projectile) a stylized glowing 2D crossed-ribbon
        /// bullet tracer bolt + weapon-matched TrailRenderer gradient. Zero per-shot allocations!
        /// </summary>
        public static void ConfigureProjectileBulletVfx(
            Transform projectileRoot,
            TrailRenderer trail,
            string weaponName,
            bool isExplosive,
            bool enable,
            ref MeshRenderer cachedRenderer,
            ref MaterialPropertyBlock cachedMpb)
        {
            if (projectileRoot == null) return;

            if (!enable)
            {
                if (cachedRenderer != null && cachedRenderer.gameObject.activeSelf)
                {
                    cachedRenderer.gameObject.SetActive(false);
                }
                return;
            }

            EnsureSharedAssets();
            if (s_bulletCrossMesh == null || s_bulletMat == null) return;

            EnsureBulletVfxChild(projectileRoot, ref cachedRenderer, ref cachedMpb);

            if (cachedRenderer == null) return;

            if (!cachedRenderer.gameObject.activeSelf)
            {
                cachedRenderer.gameObject.SetActive(true);
            }

            ResolveBulletStyle(
                weaponName,
                isExplosive,
                out Color glowCol,
                out Color coreCol,
                out float emission,
                out float widthScale,
                out float lengthScale,
                out Gradient trailGrad,
                out float trailWidth,
                out float trailDuration);

            // Counteract tiny prefab root scales so bullet energy streak always reads crisply in world units
            Vector3 parentScale = projectileRoot.localScale;
            float invX = Mathf.Abs(parentScale.x) > 0.001f ? (1f / Mathf.Abs(parentScale.x)) : 1f;
            float invY = Mathf.Abs(parentScale.y) > 0.001f ? (1f / Mathf.Abs(parentScale.y)) : 1f;
            float invZ = Mathf.Abs(parentScale.z) > 0.001f ? (1f / Mathf.Abs(parentScale.z)) : 1f;
            cachedRenderer.transform.localScale = new Vector3(widthScale * invX, widthScale * invY, lengthScale * invZ);

            if (cachedMpb == null) cachedMpb = new MaterialPropertyBlock();
            cachedMpb.SetColor(PropInkColor, Color.black);
            cachedMpb.SetColor(PropGlowColor, glowCol);
            cachedMpb.SetColor(PropCoreColor, coreCol);
            cachedMpb.SetFloat(PropEmissionStrength, emission);
            cachedMpb.SetFloat(PropInkStrength, 0f);
            cachedMpb.SetFloat(PropProgress, 0f);
            cachedMpb.SetFloat(PropOpacity, 1f);
            cachedRenderer.SetPropertyBlock(cachedMpb);

            if (trail != null)
            {
                trail.enabled = true;
                trail.startWidth = trailWidth;
                trail.endWidth = 0f;
                trail.time = trailDuration;
                if (trailGrad != null)
                {
                    trail.colorGradient = trailGrad;
                }
            }
        }

        private static void ResolveBulletStyle(
            string weaponName,
            bool isExplosive,
            out Color glowColor,
            out Color coreColor,
            out float emission,
            out float widthScale,
            out float lengthScale,
            out Gradient trailGradient,
            out float trailWidth,
            out float trailDuration)
        {
            string w = (weaponName ?? "").ToLowerInvariant();
            EnsureTrailGradients();

            // Default (Pistol / Revolver): Crisp Molten Gold-White anime tracer bolt
            glowColor = new Color(1.00f, 0.72f, 0.16f, 1f);
            coreColor = new Color(1.00f, 0.99f, 0.90f, 1f);
            emission = 1.95f;
            widthScale = 0.34f;
            lengthScale = 1.20f;
            trailGradient = s_trailGold;
            trailWidth = 0.10f;
            trailDuration = 0.12f;

            if (isExplosive || w.Contains("rocket"))
            {
                glowColor = new Color(1.00f, 0.38f, 0.08f, 1f);
                coreColor = new Color(1.00f, 0.96f, 0.78f, 1f);
                emission = 2.20f;
                widthScale = 0.62f;
                lengthScale = 1.85f;
                trailGradient = s_trailRocket;
                trailWidth = 0.26f;
                trailDuration = 0.22f;
            }
            else if (w.Contains("sniper"))
            {
                glowColor = new Color(0.20f, 0.86f, 1.00f, 1f);
                coreColor = new Color(0.95f, 0.99f, 1.00f, 1f);
                emission = 2.35f;
                widthScale = 0.42f;
                lengthScale = 2.35f;
                trailGradient = s_trailSniper;
                trailWidth = 0.14f;
                trailDuration = 0.20f;
            }
            else if (w.Contains("shotgun"))
            {
                glowColor = new Color(1.00f, 0.42f, 0.12f, 1f);
                coreColor = new Color(1.00f, 0.95f, 0.76f, 1f);
                emission = 2.05f;
                widthScale = 0.30f;
                lengthScale = 0.95f;
                trailGradient = s_trailShotgun;
                trailWidth = 0.09f;
                trailDuration = 0.09f;
            }
            else if (w.Contains("rifle") || w.Contains("ak"))
            {
                glowColor = new Color(1.00f, 0.64f, 0.14f, 1f);
                coreColor = new Color(1.00f, 0.98f, 0.88f, 1f);
                emission = 2.05f;
                widthScale = 0.38f;
                lengthScale = 1.55f;
                trailGradient = s_trailGold;
                trailWidth = 0.12f;
                trailDuration = 0.14f;
            }
            else if (w.Contains("smg") || w.Contains("uzi"))
            {
                glowColor = new Color(1.00f, 0.78f, 0.22f, 1f);
                coreColor = new Color(1.00f, 0.99f, 0.92f, 1f);
                emission = 1.85f;
                widthScale = 0.26f;
                lengthScale = 1.05f;
                trailGradient = s_trailGold;
                trailWidth = 0.075f;
                trailDuration = 0.095f;
            }
        }

        private static void EnsureTrailGradients()
        {
            if (s_trailGold == null)
            {
                s_trailGold = BuildTrailGradient(
                    new Color(1.00f, 0.98f, 0.88f),
                    new Color(1.00f, 0.72f, 0.16f),
                    new Color(1.00f, 0.40f, 0.05f));
            }
            if (s_trailShotgun == null)
            {
                s_trailShotgun = BuildTrailGradient(
                    new Color(1.00f, 0.95f, 0.75f),
                    new Color(1.00f, 0.42f, 0.10f),
                    new Color(0.85f, 0.14f, 0.04f));
            }
            if (s_trailSniper == null)
            {
                s_trailSniper = BuildTrailGradient(
                    new Color(0.96f, 0.99f, 1.00f),
                    new Color(0.24f, 0.86f, 1.00f),
                    new Color(0.08f, 0.40f, 0.95f));
            }
            if (s_trailRocket == null)
            {
                s_trailRocket = BuildTrailGradient(
                    new Color(1.00f, 0.94f, 0.72f),
                    new Color(1.00f, 0.44f, 0.08f),
                    new Color(0.45f, 0.12f, 0.04f));
            }
        }

        private static Gradient BuildTrailGradient(Color head, Color mid, Color tail)
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(head, 0.0f),
                    new GradientColorKey(mid, 0.35f),
                    new GradientColorKey(tail, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.0f),
                    new GradientAlphaKey(0.65f, 0.45f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            return g;
        }

        /// <summary>
        /// Spawns a camera-facing 2D Black-Ink comic starburst on bullet hit (wall/obstacle or enemy).
        /// </summary>
        public static void SpawnImpact(Vector3 hitPos, Vector3 hitNormal, bool isEnemyHit = false, float scale = 1f)
        {
            StylizedGunVfx vfx = Acquire();
            if (vfx == null || s_impactMat == null) return;

            Color glowCol = isEnemyHit
                ? new Color(1.00f, 0.34f, 0.14f, 1f)  // Punchy crimson-orange comic hit flash
                : new Color(1.00f, 0.72f, 0.18f, 1f); // Crisp golden-yellow wall spark
            Color coreCol = new Color(1.00f, 0.98f, 0.88f, 1f);

            float finalScale = Mathf.Clamp(0.68f * scale, 0.35f, 2.2f) * Random.Range(0.88f, 1.15f);
            Vector3 offsetPos = hitPos + (hitNormal.sqrMagnitude > 0.01f ? hitNormal.normalized * 0.08f : Vector3.up * 0.12f);

            vfx.Play(
                kind: BurstKind.ImpactBillboard,
                mesh: s_centeredQuadMesh,
                mat: s_impactMat,
                pos: offsetPos,
                rot: Quaternion.identity,
                startScale: finalScale * 0.35f,
                peakScale: finalScale * 1.15f,
                endScale: finalScale * 1.05f,
                duration: isEnemyHit ? 0.15f : 0.13f,
                billboardRollDeg: Random.Range(0f, 360f),
                inkColor: new Color(0.02f, 0.015f, 0.03f, 1f),
                glowColor: glowCol,
                coreColor: coreCol,
                emission: isEnemyHit ? 1.85f : 1.65f);
        }

        /// <summary>
        /// Spawns a multi-layered Zero-ParticleSystem 2D Stylized Explosion (ground shockwave ring(s) +
        /// blinding comic starburst flash + radially bursting pooled 2D stylized blast clouds).
        /// Supports Fire (Grenade/Rocket/C4), AcidBile (Boomer/Landmine), Electric (Kamikaze), and ShockSlam (Boss/Hammer).
        /// </summary>
        public static void SpawnExplosion(Vector3 centerPos, float radius = 3.0f, ExplosionVfxStyle style = ExplosionVfxStyle.Fire)
        {
            float clampedR = Mathf.Clamp(radius, 1.2f, 8.0f);
            ResolveExplosionPalette(style, out Color ringGlow, out Color burstGlow, out Color coreCol, out Color puffGlow, out Color puffCore);
            Color inkCol = new Color(0.02f, 0.015f, 0.03f, 1f);

            // 1. Expanding ground-aligned stylized shockwave ring
            StylizedGunVfx ring = Acquire();
            if (ring != null && s_shockRingMat != null)
            {
                ring.Play(
                    kind: BurstKind.GroundShockRing,
                    mesh: s_centeredQuadMesh,
                    mat: s_shockRingMat,
                    pos: new Vector3(centerPos.x, Mathf.Max(0.10f, centerPos.y * 0.25f + 0.10f), centerPos.z),
                    rot: Quaternion.Euler(90f, Random.Range(0f, 360f), 0f),
                    startScale: clampedR * 0.42f,
                    peakScale: clampedR * 1.95f,
                    endScale: clampedR * 2.25f,
                    duration: style == ExplosionVfxStyle.ShockSlam ? 0.36f : 0.32f,
                    billboardRollDeg: 0f,
                    inkColor: inkCol,
                    glowColor: ringGlow,
                    coreColor: coreCol,
                    emission: 1.90f);
            }

            // 2. Secondary tighter fast inner shockwave ring for heavy blasts & ground slams
            if (clampedR >= 2.8f || style == ExplosionVfxStyle.ShockSlam)
            {
                StylizedGunVfx innerRing = Acquire();
                if (innerRing != null && s_shockRingMat != null)
                {
                    innerRing.Play(
                        kind: BurstKind.GroundShockRing,
                        mesh: s_centeredQuadMesh,
                        mat: s_shockRingMat,
                        pos: new Vector3(centerPos.x, Mathf.Max(0.14f, centerPos.y * 0.25f + 0.14f), centerPos.z),
                        rot: Quaternion.Euler(90f, Random.Range(0f, 360f), 0f),
                        startScale: clampedR * 0.22f,
                        peakScale: clampedR * 1.25f,
                        endScale: clampedR * 1.50f,
                        duration: 0.22f,
                        billboardRollDeg: 0f,
                        inkColor: inkCol,
                        glowColor: burstGlow,
                        coreColor: coreCol,
                        emission: 2.15f);
                }
            }

            // 3. Central dramatic comic starburst flash
            StylizedGunVfx burst = Acquire();
            if (burst != null && s_impactMat != null)
            {
                burst.Play(
                    kind: BurstKind.ImpactBillboard,
                    mesh: s_centeredQuadMesh,
                    mat: s_impactMat,
                    pos: centerPos + Vector3.up * 0.48f,
                    rot: Quaternion.identity,
                    startScale: clampedR * 0.38f,
                    peakScale: clampedR * 1.52f,
                    endScale: clampedR * 1.28f,
                    duration: 0.25f,
                    billboardRollDeg: Random.Range(0f, 360f),
                    inkColor: inkCol,
                    glowColor: burstGlow,
                    coreColor: coreCol,
                    emission: 2.15f);
            }

            // 4. Radially bursting pooled 2D billowing blast clouds (reuses FlamethrowerConeVfx zero-GC puff pool)
            int cloudCount = style == ExplosionVfxStyle.ShockSlam ? 4 : (clampedR >= 3.5f ? 6 : 5);
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < cloudCount; i++)
            {
                float angle = baseAngle + (i / (float)cloudCount) * Mathf.PI * 2f + Random.Range(-0.28f, 0.28f);
                float radialSpd = clampedR * Random.Range(1.45f, 2.35f);
                Vector3 vel = new Vector3(
                    Mathf.Cos(angle) * radialSpd,
                    style == ExplosionVfxStyle.ShockSlam ? Random.Range(0.4f, 1.2f) : Random.Range(1.0f, 2.6f),
                    Mathf.Sin(angle) * radialSpd);

                Vector3 puffPos = centerPos + new Vector3(Mathf.Cos(angle) * 0.32f, 0.38f, Mathf.Sin(angle) * 0.32f);
                float s0 = Mathf.Clamp(clampedR * 0.28f, 0.55f, 1.35f) * Random.Range(0.85f, 1.15f);
                float s1 = s0 * Random.Range(1.95f, 2.45f);
                float life = Random.Range(0.30f, 0.46f);

                FlamethrowerConeVfx.SpawnFlamePuff(
                    worldPos: puffPos,
                    initialVelocity: vel,
                    startScale: s0,
                    endScale: s1,
                    lifetime: life,
                    emission: 1.95f,
                    overrideGlow: style == ExplosionVfxStyle.Fire ? (Color?)null : puffGlow,
                    overrideCore: style == ExplosionVfxStyle.Fire ? (Color?)null : puffCore,
                    inkStrength: 1f);
            }
        }

        private static void ResolveExplosionPalette(
            ExplosionVfxStyle style,
            out Color ringGlow,
            out Color burstGlow,
            out Color coreColor,
            out Color puffGlow,
            out Color puffCore)
        {
            switch (style)
            {
                case ExplosionVfxStyle.AcidBile:
                    ringGlow = new Color(0.28f, 0.94f, 0.16f, 1f);
                    burstGlow = new Color(0.45f, 1.00f, 0.22f, 1f);
                    coreColor = new Color(0.92f, 1.00f, 0.72f, 1f);
                    puffGlow = new Color(0.24f, 0.88f, 0.14f, 1f);
                    puffCore = new Color(0.86f, 1.00f, 0.54f, 1f);
                    break;

                case ExplosionVfxStyle.Electric:
                    ringGlow = new Color(0.16f, 0.84f, 1.00f, 1f);
                    burstGlow = new Color(0.32f, 0.92f, 1.00f, 1f);
                    coreColor = new Color(0.96f, 0.99f, 1.00f, 1f);
                    puffGlow = new Color(0.18f, 0.78f, 1.00f, 1f);
                    puffCore = new Color(0.92f, 0.99f, 1.00f, 1f);
                    break;

                case ExplosionVfxStyle.ShockSlam:
                    ringGlow = new Color(1.00f, 0.54f, 0.14f, 1f);
                    burstGlow = new Color(1.00f, 0.70f, 0.22f, 1f);
                    coreColor = new Color(1.00f, 0.97f, 0.84f, 1f);
                    puffGlow = new Color(0.88f, 0.56f, 0.26f, 1f);
                    puffCore = new Color(1.00f, 0.88f, 0.62f, 1f);
                    break;

                case ExplosionVfxStyle.Fire:
                default:
                    ringGlow = new Color(1.00f, 0.46f, 0.10f, 1f);
                    burstGlow = new Color(1.00f, 0.34f, 0.08f, 1f);
                    coreColor = new Color(1.00f, 0.98f, 0.84f, 1f);
                    puffGlow = new Color(1.00f, 0.42f, 0.08f, 1f);
                    puffCore = new Color(1.00f, 0.96f, 0.78f, 1f);
                    break;
            }
        }

        private static void ResolveWeaponFlashStyle(
            string weaponName,
            out Color glowColor,
            out Color coreColor,
            out float emission,
            out float scale,
            out float duration)
        {
            string w = (weaponName ?? "").ToLowerInvariant();

            // Default: Bright Molten Gold-White with bold Black Ink contour
            glowColor = new Color(1.00f, 0.68f, 0.14f, 1f);
            coreColor = new Color(1.00f, 0.98f, 0.88f, 1f);
            emission = 1.70f;
            scale = 0.88f;
            duration = 0.095f;

            if (w.Contains("shotgun"))
            {
                glowColor = new Color(1.00f, 0.40f, 0.12f, 1f);
                coreColor = new Color(1.00f, 0.94f, 0.72f, 1f);
                emission = 1.90f;
                scale = 1.32f;
                duration = 0.125f;
            }
            else if (w.Contains("sniper"))
            {
                glowColor = new Color(0.24f, 0.84f, 1.00f, 1f);
                coreColor = new Color(0.94f, 0.99f, 1.00f, 1f);
                emission = 1.95f;
                scale = 1.28f;
                duration = 0.115f;
            }
            else if (w.Contains("rocket"))
            {
                glowColor = new Color(1.00f, 0.34f, 0.08f, 1f);
                coreColor = new Color(1.00f, 0.95f, 0.75f, 1f);
                emission = 2.00f;
                scale = 1.65f;
                duration = 0.15f;
            }
            else if (w.Contains("rifle") || w.Contains("ak") || w.Contains("revolver"))
            {
                scale = 1.06f;
                duration = 0.105f;
            }
            else if (w.Contains("smg") || w.Contains("uzi"))
            {
                scale = 0.80f;
                duration = 0.080f;
            }
        }

        private static void EnsurePoolRoot()
        {
            if (s_poolRoot != null) return;

            // Scene changed or first run — purge any destroyed references from previous scene
            s_pool.Clear();
            s_active.Clear();

            GameObject root = new GameObject("[Pool] StylizedGunVfx");
            s_poolRoot = root.transform;
        }

        private static StylizedGunVfx CreatePooledInstance()
        {
            GameObject go = new GameObject("StylizedInkGunVfx");
            if (s_poolRoot != null) go.transform.SetParent(s_poolRoot, false);
            StylizedGunVfx comp = go.AddComponent<StylizedGunVfx>();
            comp.InitComponents();
            return comp;
        }

        private static StylizedGunVfx Acquire()
        {
            EnsureSharedAssets();
            EnsurePoolRoot();

            while (s_pool.Count > 0)
            {
                StylizedGunVfx item = s_pool.Dequeue();
                if (item != null)
                {
                    item.gameObject.SetActive(true);
                    s_active.Add(item);
                    return item;
                }
            }

            // Hard cap reached during extreme Co-op burst: recycle oldest active VFX (zero alloc, zero Destroy)
            if (s_active.Count >= MaxPoolSize)
            {
                for (int i = 0; i < s_active.Count; i++)
                {
                    StylizedGunVfx oldest = s_active[i];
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

            StylizedGunVfx created = CreatePooledInstance();
            s_active.Add(created);
            return created;
        }

        private void InitComponents()
        {
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            _meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _mpb = new MaterialPropertyBlock();
        }

        private void Play(
            BurstKind kind,
            Mesh mesh,
            Material mat,
            Vector3 pos,
            Quaternion rot,
            float startScale,
            float peakScale,
            float endScale,
            float duration,
            float billboardRollDeg,
            Color inkColor,
            Color glowColor,
            Color coreColor,
            float emission,
            float inkStrength = 1f)
        {
            _kind = kind;
            _elapsed = 0f;
            _duration = Mathf.Max(0.06f, duration);
            _startScale = startScale;
            _peakScale = peakScale;
            _endScale = endScale;
            _billboardRollDeg = billboardRollDeg;
            _isPlaying = true;

            _meshFilter.sharedMesh = mesh;
            _meshRenderer.sharedMaterial = mat;

            transform.position = pos;
            if (kind == BurstKind.ImpactBillboard)
            {
                ApplyCameraBillboard();
            }
            else
            {
                transform.rotation = rot;
            }
            transform.localScale = Vector3.one * startScale;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.SetColor(PropInkColor, inkColor);
            _mpb.SetColor(PropGlowColor, glowColor);
            _mpb.SetColor(PropCoreColor, coreColor);
            _mpb.SetFloat(PropEmissionStrength, emission);
            _mpb.SetFloat(PropInkStrength, inkStrength);
            _mpb.SetFloat(PropProgress, 0f);
            _mpb.SetFloat(PropOpacity, 1f);
            _meshRenderer.SetPropertyBlock(_mpb);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            float scale;
            if (_kind == BurstKind.GroundShockRing)
            {
                float eased = 1f - (1f - t) * (1f - t);
                scale = Mathf.Lerp(_startScale, _endScale, eased);
            }
            else if (t < 0.28f)
            {
                float k = t / 0.28f;
                scale = Mathf.Lerp(_startScale, _peakScale, 1f - (1f - k) * (1f - k));
            }
            else
            {
                float k = (t - 0.28f) / 0.72f;
                scale = Mathf.Lerp(_peakScale, _endScale, k);
            }

            transform.localScale = Vector3.one * scale;

            if (_kind == BurstKind.ImpactBillboard)
            {
                ApplyCameraBillboard();
            }

            _mpb.SetFloat(PropProgress, t);
            _meshRenderer.SetPropertyBlock(_mpb);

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
                transform.rotation = s_cachedCam.transform.rotation * Quaternion.Euler(0f, 0f, _billboardRollDeg);
            }
            else
            {
                transform.rotation = Quaternion.Euler(60f, 0f, _billboardRollDeg);
            }
        }

        private void ReturnToPool()
        {
            _isPlaying = false;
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
        //  Shared Meshes & Materials (1 Material per Texture -> Clean SRP Batching)
        // =========================================================================

        private static void EnsureSharedAssets()
        {
            if (s_muzzleCrossMesh == null)
            {
                s_muzzleCrossMesh = BuildMuzzleCrossedQuadMesh();
            }
            if (s_centeredQuadMesh == null)
            {
                s_centeredQuadMesh = BuildCenteredQuadMesh();
            }
            if (s_bulletCrossMesh == null)
            {
                s_bulletCrossMesh = BuildBulletCrossedQuadMesh();
            }

            Shader sh = Shader.Find(ShaderName);
            if (sh == null)
            {
                return;
            }

            if (s_muzzleMat == null) s_muzzleMat = CreateSharedMaterial(sh, "Mat_StylizedInkMuzzle_Shared");
            if (s_impactMat == null) s_impactMat = CreateSharedMaterial(sh, "Mat_StylizedInkImpact_Shared");
            if (s_shockRingMat == null) s_shockRingMat = CreateSharedMaterial(sh, "Mat_StylizedInkShockRing_Shared");
            if (s_bulletMat == null) s_bulletMat = CreateSharedMaterial(sh, "Mat_StylizedBullet_Shared");

            BindTextureIfAvailable(s_muzzleMat, MuzzleKey, "VFX_InkMuzzleFlash");
            BindTextureIfAvailable(s_impactMat, ImpactKey, "VFX_InkImpactBurst");
            BindTextureIfAvailable(s_shockRingMat, ShockRingKey, "VFX_InkShockRing");
            BindTextureIfAvailable(s_bulletMat, BulletKey, "VFX_StylizedBullet");

            if (!AddressableManager.IsPreloadComplete && !s_addressablesRefreshSubscribed)
            {
                AddressableManager.OnPreloadCompleted += RefreshTexturesAfterAddressablesPreload;
                s_addressablesRefreshSubscribed = true;
            }
        }

        private static Material CreateSharedMaterial(Shader shader, string materialName)
        {
            Material material = new Material(shader) { name = materialName };
            material.SetTexture(PropMainTex, GetTransparentFallbackTexture());
            return material;
        }

        private static Texture2D GetTransparentFallbackTexture()
        {
            if (s_transparentFallbackTexture == null)
            {
                s_transparentFallbackTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true)
                {
                    name = "StylizedVfx_TransparentFallback",
                    hideFlags = HideFlags.HideAndDontSave
                };
                s_transparentFallbackTexture.SetPixel(0, 0, Color.clear);
                s_transparentFallbackTexture.Apply(false, true);
            }

            return s_transparentFallbackTexture;
        }

        private static void BindTextureIfAvailable(Material material, string addressableKey, string fileNameNoExt)
        {
            if (material == null) return;

            Texture currentTexture = material.GetTexture(PropMainTex);
            if (currentTexture != null && currentTexture != s_transparentFallbackTexture && currentTexture != Texture2D.whiteTexture)
            {
                return;
            }

            Texture2D texture = LoadVfxTexture(addressableKey, fileNameNoExt);
            if (texture != null)
            {
                material.SetTexture(PropMainTex, texture);
            }
        }

        private static void RefreshTexturesAfterAddressablesPreload()
        {
            AddressableManager.OnPreloadCompleted -= RefreshTexturesAfterAddressablesPreload;
            s_addressablesRefreshSubscribed = false;
            EnsureSharedAssets();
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
        /// Builds 2 crossed directional quads anchored at barrel origin (z=0 -> z=+1.15)
        /// tilted ±24° around the +Z barrel axis so the 2D comic muzzle flash reads boldly from top-down cameras.
        /// </summary>
        private static Mesh BuildMuzzleCrossedQuadMesh()
        {
            const float halfW = 0.62f;
            const float zStart = -0.24f;
            const float zEnd = 1.16f;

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
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(0f, 1f);
                uvs[vi + 3] = new Vector2(1f, 1f);

                int ti = q * 6;
                tris[ti + 0] = vi + 0;
                tris[ti + 1] = vi + 2;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 1;
                tris[ti + 4] = vi + 2;
                tris[ti + 5] = vi + 3;
            }

            Mesh m = new Mesh { name = "StylizedMuzzleCrossQuad" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Builds 2 crossed directional quads along the +Z bullet travel axis (u=0 tail at z=-1.10 -> u=1 nose at z=+0.18)
        /// tilted ±28° so the glowing anime bullet bolt reads sharply from top-down and angled cameras.
        /// </summary>
        private static Mesh BuildBulletCrossedQuadMesh()
        {
            const float halfW = 0.50f;
            const float zTail = -1.10f;
            const float zHead = 0.18f;

            Vector3[] verts = new Vector3[8];
            Vector2[] uvs = new Vector2[8];
            int[] tris = new int[12];

            float[] tilts = { 28f * Mathf.Deg2Rad, -28f * Mathf.Deg2Rad };
            for (int q = 0; q < 2; q++)
            {
                float c = Mathf.Cos(tilts[q]);
                float s = Mathf.Sin(tilts[q]);
                int vi = q * 4;

                verts[vi + 0] = new Vector3(-halfW * c, -halfW * s, zTail);
                verts[vi + 1] = new Vector3( halfW * c,  halfW * s, zTail);
                verts[vi + 2] = new Vector3(-halfW * c, -halfW * s, zHead);
                verts[vi + 3] = new Vector3( halfW * c,  halfW * s, zHead);

                // VFX_StylizedBullet.png runs left(u=0, tail) -> right(u=1, nose)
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

            Mesh m = new Mesh { name = "StylizedBulletCrossQuad" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCenteredQuadMesh()
        {
            Mesh m = new Mesh { name = "StylizedBurstQuad" };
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
