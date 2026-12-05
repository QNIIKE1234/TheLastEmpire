using System.Collections.Generic;
using UnityEngine;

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
        [SerializeField] private float minIntensity = 5.5f;
        [SerializeField] private float maxIntensity = 8.0f;
        [SerializeField] private float lightRange = 18.0f;
        [SerializeField] private Color lightColor = new Color(1.0f, 0.68f, 0.30f);

        [Header("Night Vision Expansion")]
        [Tooltip("เปอร์เซ็นต์ขยายระยะการมองเห็นตอนกลางคืนเมื่ออยู่ใกล้กองไฟ (0.70 = +70%)")]
        [SerializeField] private float nightVisionBonus = 0.70f;

        [Tooltip("รัศมีตรวจจับว่าผู้เล่นอยู่ใกล้กองไฟ (เมตร)")]
        [SerializeField] private float visionAuraRadius = 14.0f;

        [Tooltip("รัศมีวงสว่างของกองไฟบนหน้าจอ Shader เทียบเท่าระยะเลนส์ Night Vision")]
        [SerializeField] private float lightHoleRadius = 0.92f;

        public float VisionAuraRadius => visionAuraRadius;
        public float NightVisionBonus => nightVisionBonus;
        public float LightHoleRadius => lightHoleRadius;

        private PlayerController _activePlayer;
        private bool _isPlayerInsideAura = false;
        private float _flickerSeed;

        private void OnEnable()
        {
            if (!ActiveCampfires.Contains(this))
            {
                ActiveCampfires.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveCampfires.Remove(this);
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
            }

            // สร้าง Trigger สำหรับเช็คระยะออร่ากองไฟ (Aura Trigger) แยกต่างหาก ไม่ทับ Physical Collider
            SphereCollider auraTrigger = gameObject.AddComponent<SphereCollider>();
            auraTrigger.isTrigger = true;
            auraTrigger.radius = auraRadius;
            auraTrigger.center = transform.InverseTransformPoint(transform.position + Vector3.up * 0.4f);
        }

        private void Update()
        {
            if (fireLight != null)
            {
                float noise = Mathf.PerlinNoise(Time.time * 6.5f, _flickerSeed);
                fireLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, noise);
            }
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

