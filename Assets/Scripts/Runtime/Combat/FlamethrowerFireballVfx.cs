using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// 2D Stylized Black-Ink Inferno Fireball VFX for Legendary Flamethrower RMB skill (ZERO ParticleSystem).
    /// Renders a spinning camera-facing comic flame corona + pooled 2D swirling flame trail puffs + shared TrailRenderer.
    /// Works cleanly with Projectile & ObjectPoolManager (key: "FlamethrowerFireball") in both Solo & Co-op.
    /// </summary>
    public class FlamethrowerFireballVfx : MonoBehaviour
    {
        [SerializeField] private float coreScale = 1.45f;
        [SerializeField] private float puffSpawnInterval = 0.028f;
        [SerializeField] private float lightRange = 9f;
        [SerializeField] private float lightIntensity = 4.5f;

        private static readonly int PropInkColor = Shader.PropertyToID("_InkColor");
        private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropInkStrength = Shader.PropertyToID("_InkStrength");
        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");

        private static Material s_sharedTrailMat;
        private static Gradient s_sharedTrailGradient;
        private static Camera s_cachedCam;

        private Transform _coronaTransform;
        private MeshRenderer _coronaRenderer;
        private MaterialPropertyBlock _coronaMpb;

        private Light _fireLight;
        private TrailRenderer _trail;
        private bool _configured = false;

        private float _spinDeg = 0f;
        private float _puffTimer = 0f;
        private float _seedOffset = 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_sharedTrailMat = null;
            s_sharedTrailGradient = null;
            s_cachedCam = null;
        }

        private void Awake()
        {
            _seedOffset = Random.Range(0f, 50f);
            EnsureConfigured();
        }

        private void OnEnable()
        {
            EnsureConfigured();
            _spinDeg = Random.Range(0f, 360f);
            _puffTimer = 0f;

            if (_coronaRenderer != null) _coronaRenderer.enabled = true;
            if (_fireLight != null) _fireLight.enabled = true;
            if (_trail != null) _trail.Clear();
        }

        private void OnDisable()
        {
            if (_coronaRenderer != null) _coronaRenderer.enabled = false;
            if (_fireLight != null) _fireLight.enabled = false;
            if (_trail != null) _trail.Clear();
        }

        private void EnsureConfigured()
        {
            if (_configured && _coronaRenderer != null) return;

            // Silence any legacy ParticleSystem & hide legacy primitive Sphere / old wake sheet on prefab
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

            Transform legacySphere = transform.Find("FireballCore");
            if (legacySphere != null) legacySphere.gameObject.SetActive(false);

            Transform oldWake = transform.Find("StylizedFireballWake");
            if (oldWake != null) oldWake.gameObject.SetActive(false);

            Material puffMat = FlamethrowerConeVfx.GetOrCreateFlameMaterial();
            Mesh quadMesh = FlamethrowerConeVfx.GetOrCreatePuffQuadMesh();

            // 1. Spinning Camera-Facing 2D Stylized Comic Fireball Head
            Transform existingCorona = transform.Find("StylizedFireballCorona");
            if (existingCorona != null)
            {
                _coronaTransform = existingCorona;
                _coronaRenderer = existingCorona.GetComponent<MeshRenderer>();
            }
            else
            {
                GameObject coronaGo = new GameObject("StylizedFireballCorona");
                coronaGo.transform.SetParent(transform, false);
                coronaGo.transform.localPosition = Vector3.zero;
                MeshFilter mf = coronaGo.AddComponent<MeshFilter>();
                mf.sharedMesh = quadMesh;
                _coronaRenderer = coronaGo.AddComponent<MeshRenderer>();
                _coronaRenderer.sharedMaterial = puffMat;
                _coronaRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _coronaRenderer.receiveShadows = false;
                _coronaRenderer.lightProbeUsage = LightProbeUsage.Off;
                _coronaRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _coronaTransform = coronaGo.transform;
            }

            if (_coronaMpb == null) _coronaMpb = new MaterialPropertyBlock();
            if (_coronaRenderer != null)
            {
                _coronaMpb.SetColor(PropInkColor, new Color(0.02f, 0.015f, 0.02f, 1f));
                _coronaMpb.SetColor(PropGlowColor, new Color(1.00f, 0.44f, 0.06f, 1f));
                _coronaMpb.SetColor(PropCoreColor, new Color(1.00f, 0.99f, 0.86f, 1f));
                _coronaMpb.SetFloat(PropEmissionStrength, 2.25f);
                _coronaMpb.SetFloat(PropInkStrength, 1f);
                _coronaMpb.SetFloat(PropProgress, 0f);
                _coronaMpb.SetFloat(PropOpacity, 1f);
                _coronaRenderer.SetPropertyBlock(_coronaMpb);
            }

            // 2. Shared-material TrailRenderer ribbon (zero per-instance Material allocation)
            _trail = GetComponent<TrailRenderer>();
            if (_trail != null)
            {
                if (s_sharedTrailMat == null)
                {
                    Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                    if (trailShader != null) s_sharedTrailMat = new Material(trailShader) { name = "Mat_FireballTrail_Shared" };
                }
                if (s_sharedTrailMat != null) _trail.sharedMaterial = s_sharedTrailMat;

                if (s_sharedTrailGradient == null)
                {
                    s_sharedTrailGradient = new Gradient();
                    s_sharedTrailGradient.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 0.0f),
                            new GradientColorKey(new Color(1.00f, 0.45f, 0.06f), 0.40f),
                            new GradientColorKey(new Color(0.72f, 0.10f, 0.02f), 1.0f)
                        },
                        new[]
                        {
                            new GradientAlphaKey(0.95f, 0.0f),
                            new GradientAlphaKey(0.65f, 0.50f),
                            new GradientAlphaKey(0.0f, 1.0f)
                        });
                }
                _trail.colorGradient = s_sharedTrailGradient;
                _trail.startWidth = 0.55f;
                _trail.endWidth = 0f;
                _trail.time = 0.24f;
            }

            // 3. Lightweight non-shadow dynamic fire glow light
            _fireLight = GetComponentInChildren<Light>(true);
            if (_fireLight == null)
            {
                GameObject lgo = new GameObject("FireballLight");
                lgo.transform.SetParent(transform, false);
                _fireLight = lgo.AddComponent<Light>();
                _fireLight.type = LightType.Point;
                _fireLight.shadows = LightShadows.None;
            }
            _fireLight.color = new Color(1f, 0.42f, 0.08f, 1f);
            _fireLight.range = lightRange;
            _fireLight.intensity = lightIntensity;
            _fireLight.shadows = LightShadows.None;

            _configured = true;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_coronaTransform != null)
            {
                _spinDeg += 460f * dt;
                float pulse = 1f + Mathf.Sin(Time.time * 26f + _seedOffset) * 0.11f;
                float s = Mathf.Max(1.35f, coreScale) * pulse;
                _coronaTransform.localScale = Vector3.one * s;

                if (s_cachedCam == null || !s_cachedCam.isActiveAndEnabled)
                {
                    s_cachedCam = Camera.main;
                }
                if (s_cachedCam != null)
                {
                    _coronaTransform.rotation = s_cachedCam.transform.rotation * Quaternion.Euler(0f, 0f, _spinDeg);
                }
                else
                {
                    _coronaTransform.rotation = Quaternion.Euler(60f, 0f, _spinDeg);
                }
            }

            // Emit pooled 2D stylized flame trail puffs behind the flying fireball (zero ParticleSystem, zero GC)
            _puffTimer += dt;
            float interval = Mathf.Max(0.018f, puffSpawnInterval);
            if (_puffTimer >= interval)
            {
                _puffTimer = 0f;
                Vector3 backVel = -transform.forward * Random.Range(1.2f, 2.8f)
                                  + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.25f, 0.85f), Random.Range(-0.8f, 0.8f));
                Vector3 spawnPos = transform.position - transform.forward * 0.25f;
                FlamethrowerConeVfx.SpawnFlamePuff(
                    worldPos: spawnPos,
                    initialVelocity: backVel,
                    startScale: 0.78f * Random.Range(0.85f, 1.15f),
                    endScale: 1.55f * Random.Range(0.85f, 1.15f),
                    lifetime: Random.Range(0.24f, 0.36f),
                    emission: 1.95f);
            }
        }
    }
}
