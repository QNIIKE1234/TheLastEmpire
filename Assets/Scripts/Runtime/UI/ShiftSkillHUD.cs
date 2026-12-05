using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TheLastEmpire
{
    /// <summary>
    /// Component ควบคุมการแสดงผล Cooldown ของปุ่ม Shift (Shiftskill บน HUD)
    /// รองรับทั้ง Radial Fill 360 และตัวเลขนับถอยหลัง (Cooldown Text)
    /// </summary>
    public class ShiftSkillHUD : MonoBehaviour
    {
        public static ShiftSkillHUD Instance { get; private set; }

        [Header("UI References")]
        [Tooltip("Image ซ้อนทับแสดงสถานะคูลดาวน์ (Filled - Radial 360)")]
        [SerializeField] private Image cooldownImage;

        [Tooltip("Image ไอคอนพื้นหลัง")]
        [SerializeField] private Image iconImage;

        [Tooltip("Text แสดงเวลานับถอยหลัง เช่น 3.5s")]
        [SerializeField] private TMP_Text cooldownText;

        [Header("Tuning")]
        [Tooltip("true = ค่อยๆ เติมภาพสว่างขึ้นจาก 0 ถึง 1 เมื่อคูลดาวน์ลดลง (เหมาะกับกรณี Cooldown เป็นรูปสว่างวางทับเงาดำ)\nfalse = ภาพเต็ม 1 แล้วลดลงเหลือ 0 (กรณี Cooldown เป็น Mask สีดำ)")]
        [SerializeField] private bool fillRecovers = true;

        [Header("External References")]
        [Tooltip("Reference ไปยัง PlayerController ใน Scene (ตั้งค่าผ่าน Inspector หรือ Baker)")]
        [SerializeField] private PlayerController player;

        private PlayerController _player;
        private bool _wasOnCooldown = false;
        private bool _referencesResolved = false;
        private int _lastCooldownTenths = -1;
        private float _lastFillAmount = -1f;

        public void SetPlayer(PlayerController p)
        {
            player = p;
            _player = p;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
            FindPlayer();
        }

        public void ResolveReferences()
        {
            if (cooldownImage == null)
            {
                Transform cdT = transform.Find("Cooldown");
                if (cdT != null) cooldownImage = cdT.GetComponent<Image>();
            }

            if (iconImage == null)
            {
                Transform iconT = transform.Find("Icon");
                if (iconT != null) iconImage = iconT.GetComponent<Image>();
            }

            if (cooldownText == null)
            {
                Transform textT = transform.Find("CooldownText");
                if (textT != null)
                {
                    cooldownText = textT.GetComponent<TMP_Text>();
                }
                else
                {
                    // สร้าง CooldownText dynamic ตรงกลาง icon สไตล์เกม Action
                    GameObject textObj = new GameObject("CooldownText");
                    textObj.transform.SetParent(transform, false);
                    RectTransform rt = textObj.AddComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;

                    TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
                    tmp.fontSize = 24f;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.color = Color.white;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.enableWordWrapping = false;
                    tmp.raycastTarget = false;

                    // Black Outline เพื่อให้อ่านง่ายบนทุกภาพพื้นหลัง
                    tmp.outlineWidth = 0.25f;
                    tmp.outlineColor = new Color32(0, 0, 0, 255);

                    cooldownText = tmp;
                    textObj.SetActive(false);
                }
            }

            // ถ้า cooldownImage เป็น Filled Radial 360 ให้แน่ใจว่า raycastTarget ไม่ขวาง
            if (cooldownImage != null)
            {
                cooldownImage.raycastTarget = false;
            }
            if (iconImage != null)
            {
                iconImage.raycastTarget = false;
            }
            _referencesResolved = cooldownImage != null && cooldownText != null;
        }

        private void FindPlayer()
        {
            if (_player == null)
            {
                _player = player;
            }
        }

        private void Update()
        {
            if (_player == null)
            {
                FindPlayer();
                if (_player == null) return;
            }

            if (!_referencesResolved)
            {
                ResolveReferences();
            }

            IShiftAbility ability = _player.ActiveShiftAbility;
            if (ability == null)
            {
                float idleFill = fillRecovers ? 1f : 0f;
                if (cooldownImage != null && Mathf.Abs(_lastFillAmount - idleFill) > 0.001f)
                {
                    _lastFillAmount = idleFill;
                    cooldownImage.fillAmount = idleFill;
                }
                if (cooldownText != null && cooldownText.gameObject.activeSelf) cooldownText.gameObject.SetActive(false);
                _lastCooldownTenths = -1;
                return;
            }

            float cdRemaining = ability.CooldownRemaining;
            float cdDuration = ability.CooldownDuration;

            bool onCooldown = cdRemaining > 0.05f && cdDuration > 0.01f;

            if (onCooldown)
            {
                _wasOnCooldown = true;
                float ratio = Mathf.Clamp01(cdRemaining / cdDuration);
                float targetFill = fillRecovers ? (1f - ratio) : ratio;

                if (cooldownImage != null)
                {
                    if (!cooldownImage.gameObject.activeSelf) cooldownImage.gameObject.SetActive(true);
                    if (Mathf.Abs(_lastFillAmount - targetFill) > 0.003f)
                    {
                        _lastFillAmount = targetFill;
                        cooldownImage.fillAmount = targetFill;
                    }
                }

                if (cooldownText != null)
                {
                    if (!cooldownText.gameObject.activeSelf) cooldownText.gameObject.SetActive(true);
                    int tenths = Mathf.CeilToInt(cdRemaining * 10f);
                    if (tenths != _lastCooldownTenths)
                    {
                        _lastCooldownTenths = tenths;
                        cooldownText.text = $"{tenths * 0.1f:F1}";
                    }
                }
            }
            else
            {
                // เมื่อเพิ่งหายจาก Cooldown เล่น Pop Effect
                if (_wasOnCooldown)
                {
                    _wasOnCooldown = false;
                    TriggerReadyPop();
                }

                float readyFill = fillRecovers ? 1f : 0f;
                if (cooldownImage != null && Mathf.Abs(_lastFillAmount - readyFill) > 0.001f)
                {
                    _lastFillAmount = readyFill;
                    cooldownImage.fillAmount = readyFill;
                }

                if (cooldownText != null && cooldownText.gameObject.activeSelf)
                {
                    cooldownText.gameObject.SetActive(false);
                }
                _lastCooldownTenths = -1;
            }
        }

        private void TriggerReadyPop()
        {
            // ทำ Scale animation สั้นๆ ให้รู้สึกว่าสกิลพร้อมแล้ว
            transform.localScale = Vector3.one * 1.15f;
            LeanTweenOrSimpleReturn();
        }

        private void LeanTweenOrSimpleReturn()
        {
            transform.localScale = Vector3.one;
        }
    }
}

