using UnityEngine;

namespace TheLastEmpire
{
    public class PlayerHUD : MonoBehaviour
    {
        public static PlayerHUD Instance { get; private set; }

        [Header("UI References (Optional)")]
        [SerializeField] private UnityEngine.UI.Slider hpBarSliderHUD;
        [SerializeField] private UnityEngine.UI.Image hpBarFillHUD;
        [SerializeField] private UnityEngine.UI.Slider hungerSliderHUD;
        [SerializeField] private UnityEngine.UI.Image hungerBarFillHUD;
        [SerializeField] private UnityEngine.UI.Slider sanitySliderHUD;
        [SerializeField] private UnityEngine.UI.Image sanityBarFillHUD;
        [SerializeField] private TMPro.TMP_Text sanityTextHUD;
        [SerializeField] private UnityEngine.UI.Slider waterSliderHUD;
        [SerializeField] private UnityEngine.UI.Image waterBarFillHUD;
        [SerializeField] private TMPro.TMP_Text waterTextHUD;
        [SerializeField] private UnityEngine.UI.Image weaponImage;
        [SerializeField] private UnityEngine.UI.Image ammoImage;
        [SerializeField] private TMPro.TMP_Text ammoTextHUD;
        [SerializeField] private TMPro.TMP_Text hpTextHUD;

        [Header("Display Settings")]
        [Tooltip("แสดงเฉพาะตัวเลขกระสุน (ไม่โชว์ชื่อปืน เช่น ตัด PISTOL: ออก)")]
        [SerializeField] private bool showWeaponName = false;

        [Header("Game Over References")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMPro.TMP_Text daysSurvivedText;
        [SerializeField] private UnityEngine.UI.Button retryButton;

        [Header("Game Over Timing & Fade Settings")]
        [Tooltip("หน่วงเวลาก่อนเริ่ม Fade (วินาที) ให้เห็นเหตุการณ์ในเกมดำเนินต่อไป เช่น ซอมบี้วิ่งรุม")]
        [SerializeField] private float deathDelayBeforeFade = 1.0f;
        [Tooltip("ระยะเวลาในการ Fade แผง GameOver ค่อยๆ สว่างขึ้นมา (วินาที)")]
        [SerializeField] private float gameOverFadeDuration = 1.2f;
        [Tooltip("หยุดเวลาในเกมตอนตายหรือไม่ (ถ้า false เกมจะเล่นต่อไปเรื่อยๆ ไม่หยุดเวลา)")]
        [SerializeField] private bool pauseGameOnDeath = false;
        [Tooltip("สุ่ม Seed แมพใหม่ตอน Retry หรือไม่ (ถ้า false จะเล่นซ้ำ Seed เดิมและเกิดที่ Safe Zone เดิม)")]
        [SerializeField] private bool randomizeSeedOnRetry = false;

        [Header("Awakening Banner References (Optional)")]
        [Tooltip("ลากแผง AmnesiaAwakeningBanner ที่สร้างไว้มาใส่ช่องนี้ (หากไม่ลากใส่ ระบบจะค้นหาจากชื่อใน Scene ให้อัตโนมัติ)")]
        [SerializeField] private GameObject awakeningBanner;
        [SerializeField] private CanvasGroup awakeningCanvasGroup;
        [SerializeField] private TMPro.TMP_Text awakeningTitleText;
        [SerializeField] private TMPro.TMP_Text awakeningSubtitleText;
        [SerializeField] private TMPro.TMP_Text awakeningQuoteText;

        [Header("Player Reference (Optional)")]
        [SerializeField] private PlayerController player;

        private UnityEngine.UI.Slider _hpBarSlider;
        private UnityEngine.UI.Slider _hungerSlider;
        private UnityEngine.UI.Slider _sanitySlider;
        private UnityEngine.UI.Slider _waterSlider;
        private TMPro.TMP_Text _ammoText;
        private UnityEngine.UI.Image _hpBarFill;
        private UnityEngine.UI.Image _hungerBarFill;
        private UnityEngine.UI.Image _sanityBarFill;
        private UnityEngine.UI.Image _waterBarFill;
        private TMPro.TMP_Text _hpText;
        private TMPro.TMP_Text _hungerTextText;
        private TMPro.TMP_Text _sanityText;
        private TMPro.TMP_Text _waterText;
        private UnityEngine.UI.Image _weaponImage;
        private UnityEngine.UI.Image _ammoImage;
        private TMPro.TMP_Text _charBadgeText;
        private TMPro.TMP_Text _shiftSkillText;
        private bool _deathScreenShown = false;
        private GameObject _coopSpectateBanner;

        // Cached component references & dirty-check state (zero-GC HUD updates)
        private Health _cachedPlayerHealth;
        private PlayerInventory _cachedPlayerInventory;
        private UnityEngine.Events.UnityAction<float> _healthChangedHandler;
        private int _lastHpCur = int.MinValue;
        private int _lastHpMax = int.MinValue;
        private int _lastHungerCur = int.MinValue;
        private int _lastHungerMax = int.MinValue;
        private int _lastSanityCur = int.MinValue;
        private int _lastSanityMax = int.MinValue;
        private int _lastWaterCur = int.MinValue;
        private int _lastWaterMax = int.MinValue;
        private string _lastCharBadgeId;
        private int _lastWeaponMode = -1; // 0=none, 1=consumable, 2=melee, 3=ranged
        private string _lastWeaponName;
        private int _lastMag = int.MinValue;
        private int _lastReserve = int.MinValue;
        private bool _lastReloading;
        private int _lastConsumableCount = int.MinValue;
        private Sprite _lastWeaponSprite;
        private Sprite _lastAmmoSprite;

        private void Awake()
        {
            Instance = this;
        }

        public void SetPlayer(PlayerController p)
        {
            player = p;
        }

        private void Start()
        {
            SetupHUD();

            if (player != null)
            {
                player.OnAmmoChanged += UpdateHUD;
                player.OnHungerChanged += UpdateHUD;
                player.OnSanityChanged += UpdateHUD;
                player.OnWaterChanged += UpdateHUD;

                _cachedPlayerInventory = player.GetComponent<PlayerInventory>();
                if (_cachedPlayerInventory != null)
                {
                    _cachedPlayerInventory.OnInventoryChanged += UpdateHUD;
                }

                _cachedPlayerHealth = player.GetComponent<Health>() ?? player.PlayerHealth;
                if (_cachedPlayerHealth != null)
                {
                    _healthChangedHandler = HandlePlayerHealthChanged;
                    _cachedPlayerHealth.onHealthChanged.AddListener(_healthChangedHandler);
                    _cachedPlayerHealth.onDeath.AddListener(ShowDeathResultScreen);
                    Debug.Log("[PlayerHUD] Successfully hooked into Player Health events.");
                }
                else
                {
                    Debug.LogError("[PlayerHUD] Could not find Health component on Player!");
                }
                
                // Initial update
                UpdateHUD();

                // Show the cinematic amnesia waking memory monologue banner
                StartCoroutine(ShowAmnesiaWakingRoutine());
            }
            else
            {
                Debug.LogWarning("[PlayerHUD] PlayerController reference not found. HUD will not receive state updates.");
            }

            if (retryButton != null)
            {
                retryButton.onClick.AddListener(RetryGame);
            }
        }

        private void Update()
        {
            UpdateShiftAbilityDisplay();
        }

        private int _lastShiftDisplayState = -1;
        private int _lastShiftCooldownTenths = -1;
        private string _lastShiftSkillNameUpper;

        private void UpdateShiftAbilityDisplay()
        {
            if (_shiftSkillText == null || player == null || player.ActiveShiftAbility == null) return;

            string rawName = player.ActiveCharacterData != null ? player.ActiveCharacterData.shiftAbilityName : "ABILITY";
            int state;
            int tenths = -1;
            if (player.ActiveShiftAbility.IsActive)
            {
                state = 1;
            }
            else if (player.ActiveShiftAbility.CooldownRemaining > 0.05f)
            {
                state = 2;
                tenths = Mathf.CeilToInt(player.ActiveShiftAbility.CooldownRemaining * 10f);
            }
            else
            {
                state = 0;
            }

            if (state == _lastShiftDisplayState && tenths == _lastShiftCooldownTenths && _lastShiftSkillNameUpper != null)
            {
                return;
            }

            _lastShiftDisplayState = state;
            _lastShiftCooldownTenths = tenths;
            if (_lastShiftSkillNameUpper == null) _lastShiftSkillNameUpper = rawName.ToUpper();

            if (state == 1)
            {
                _shiftSkillText.text = $"<color=#00FFAA>[SHIFT] {_lastShiftSkillNameUpper} (ACTIVE)</color>";
            }
            else if (state == 2)
            {
                _shiftSkillText.text = $"<color=#FFAA00>[SHIFT] {_lastShiftSkillNameUpper} ({tenths * 0.1f:F1}s)</color>";
            }
            else
            {
                _shiftSkillText.text = $"<color=#C084FC>[SHIFT] {_lastShiftSkillNameUpper} (READY)</color>";
            }
        }

        private void HandlePlayerHealthChanged(float hp)
        {
            UpdateHUD();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            if (player != null)
            {
                player.OnAmmoChanged -= UpdateHUD;
                player.OnHungerChanged -= UpdateHUD;
                player.OnSanityChanged -= UpdateHUD;
                player.OnWaterChanged -= UpdateHUD;

                if (_cachedPlayerInventory != null)
                {
                    _cachedPlayerInventory.OnInventoryChanged -= UpdateHUD;
                }

                if (_cachedPlayerHealth != null)
                {
                    if (_healthChangedHandler != null)
                    {
                        _cachedPlayerHealth.onHealthChanged.RemoveListener(_healthChangedHandler);
                    }
                    _cachedPlayerHealth.onDeath.RemoveListener(ShowDeathResultScreen);
                }
            }

            if (retryButton != null)
            {
                retryButton.onClick.RemoveListener(RetryGame);
            }
        }

        private void SetupHUD()
        {
            // Auto-discover water slider if unassigned
            if (waterSliderHUD == null)
            {
                var sliders = Object.FindObjectsByType<UnityEngine.UI.Slider>(FindObjectsSortMode.None);
                foreach (var s in sliders)
                {
                    if (s != null && s.gameObject.name.Equals("Water_slider", System.StringComparison.OrdinalIgnoreCase))
                    {
                        waterSliderHUD = s;
                        break;
                    }
                }
            }

            // 1. Check if user assigned their own UI references in Inspector
            if (hpBarSliderHUD != null || ammoTextHUD != null || hpBarFillHUD != null || hpTextHUD != null || 
                hungerSliderHUD != null || hungerBarFillHUD != null || sanitySliderHUD != null || sanityBarFillHUD != null || 
                waterSliderHUD != null || waterBarFillHUD != null || weaponImage != null || ammoImage != null)
            {
                _hpBarSlider = hpBarSliderHUD;
                _hungerSlider = hungerSliderHUD;
                _sanitySlider = sanitySliderHUD;
                _waterSlider = waterSliderHUD;
                _ammoText = ammoTextHUD;
                _hpBarFill = hpBarFillHUD;
                _hungerBarFill = hungerBarFillHUD;
                _sanityBarFill = sanityBarFillHUD;
                _waterBarFill = waterBarFillHUD;
                _hpText = hpTextHUD;
                _sanityText = sanityTextHUD;
                _waterText = waterTextHUD;

                ResolveWeaponAndAmmoImages();
                return;
            }

            // 2. Fallback: Procedurally spawn a sleek, glassmorphic HUD panel
            Canvas hudCanvas = Object.FindFirstObjectByType<Canvas>();
            if (hudCanvas != null)
            {
                // Main glassmorphism container (Taller to hold Hunger bar and weapon icons)
                GameObject container = new GameObject("HUD_StatusPanel");
                container.transform.SetParent(hudCanvas.transform, false);

                RectTransform containerRect = container.AddComponent<RectTransform>();
                containerRect.anchorMin = new Vector2(0f, 0f); // Bottom-left
                containerRect.anchorMax = new Vector2(0f, 0f);
                containerRect.pivot = new Vector2(0f, 0f);
                containerRect.anchoredPosition = new Vector2(30f, 30f);
                containerRect.sizeDelta = new Vector2(410f, 220f);

                // Disable raycast blocking on the entire HUD container so clicks pass through to gameplay
                CanvasGroup hudCanvasGroup = container.AddComponent<CanvasGroup>();
                hudCanvasGroup.blocksRaycasts = false;

                // Panel Background
                UnityEngine.UI.Image panelBg = container.AddComponent<UnityEngine.UI.Image>();
                panelBg.color = new Color(0.08f, 0.08f, 0.1f, 0.88f); // Sleek slate dark mode
                panelBg.raycastTarget = false;

                // Cyan Border/Outline
                GameObject borderObj = new GameObject("Border");
                borderObj.transform.SetParent(container.transform, false);
                UnityEngine.UI.Image borderImg = borderObj.AddComponent<UnityEngine.UI.Image>();
                borderImg.color = new Color(0f, 0.9f, 1f, 0.3f);
                RectTransform borderRect = borderObj.GetComponent<RectTransform>();
                borderRect.anchorMin = Vector2.zero;
                borderRect.anchorMax = Vector2.one;
                borderRect.offsetMin = new Vector2(-2f, -2f);
                borderRect.offsetMax = new Vector2(2f, 2f);
                borderObj.transform.SetAsFirstSibling();

                // 2.0 Operative Character Badge (Top of panel)
                GameObject badgeObj = new GameObject("CharacterBadge");
                badgeObj.transform.SetParent(container.transform, false);
                _charBadgeText = badgeObj.AddComponent<TMPro.TextMeshProUGUI>();
                _charBadgeText.fontSize = 13f;
                _charBadgeText.color = Color.white;
                _charBadgeText.fontStyle = TMPro.FontStyles.Bold;
                _charBadgeText.alignment = TMPro.TextAlignmentOptions.Left;
                RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
                badgeRect.anchorMin = new Vector2(0.05f, 0.86f);
                badgeRect.anchorMax = new Vector2(0.95f, 0.98f);
                badgeRect.offsetMin = Vector2.zero;
                badgeRect.offsetMax = Vector2.zero;

                // 2.1 HP Bar Background Track
                GameObject hpBarObj = new GameObject("HPBarTrack");
                hpBarObj.transform.SetParent(container.transform, false);

                RectTransform hpBarRect = hpBarObj.AddComponent<RectTransform>();
                hpBarRect.anchorMin = new Vector2(0.05f, 0.67f);
                hpBarRect.anchorMax = new Vector2(0.95f, 0.84f);
                hpBarRect.offsetMin = Vector2.zero;
                hpBarRect.offsetMax = Vector2.zero;

                UnityEngine.UI.Image hpBarTrack = hpBarObj.AddComponent<UnityEngine.UI.Image>();
                hpBarTrack.color = new Color(0.3f, 0.05f, 0.05f, 0.7f);

                // HP Bar Fill (Foreground)
                GameObject hpFillObj = new GameObject("HPBarFill");
                hpFillObj.transform.SetParent(hpBarObj.transform, false);

                _hpBarFill = hpFillObj.AddComponent<UnityEngine.UI.Image>();
                _hpBarFill.color = new Color(0.1f, 0.9f, 0.2f, 1f); // Glowing vibrant green

                RectTransform hpFillRect = hpFillObj.GetComponent<RectTransform>();
                hpFillRect.anchorMin = new Vector2(0f, 0f);
                hpFillRect.anchorMax = new Vector2(1f, 1f);
                hpFillRect.offsetMin = Vector2.zero;
                hpFillRect.offsetMax = Vector2.zero;

                // HP Text overlay
                GameObject hpTextObj = new GameObject("HPText");
                hpTextObj.transform.SetParent(hpBarObj.transform, false);

                _hpText = hpTextObj.AddComponent<TMPro.TextMeshProUGUI>();
                _hpText.fontSize = 17f;
                _hpText.color = Color.white;
                _hpText.fontStyle = TMPro.FontStyles.Bold;
                _hpText.alignment = TMPro.TextAlignmentOptions.Center;

                RectTransform hpTextRect = hpTextObj.GetComponent<RectTransform>();
                hpTextRect.anchorMin = Vector2.zero;
                hpTextRect.anchorMax = Vector2.one;
                hpTextRect.offsetMin = Vector2.zero;
                hpTextRect.offsetMax = Vector2.zero;

                // 2.2 Hunger Bar Background Track
                GameObject hungerBarObj = new GameObject("HungerBarTrack");
                hungerBarObj.transform.SetParent(container.transform, false);

                RectTransform hungerBarRect = hungerBarObj.AddComponent<RectTransform>();
                hungerBarRect.anchorMin = new Vector2(0.05f, 0.46f);
                hungerBarRect.anchorMax = new Vector2(0.95f, 0.63f);
                hungerBarRect.offsetMin = Vector2.zero;
                hungerBarRect.offsetMax = Vector2.zero;

                UnityEngine.UI.Image hungerBarTrack = hungerBarObj.AddComponent<UnityEngine.UI.Image>();
                hungerBarTrack.color = new Color(0.25f, 0.15f, 0.05f, 0.7f);

                // Hunger Bar Fill (Foreground)
                GameObject hungerFillObj = new GameObject("HungerBarFill");
                hungerFillObj.transform.SetParent(hungerBarObj.transform, false);

                _hungerBarFill = hungerFillObj.AddComponent<UnityEngine.UI.Image>();
                _hungerBarFill.color = new Color(0.95f, 0.75f, 0.2f, 1f); // Warm bread yellow

                RectTransform hungerFillRect = hungerFillObj.GetComponent<RectTransform>();
                hungerFillRect.anchorMin = new Vector2(0f, 0f);
                hungerFillRect.anchorMax = new Vector2(1f, 1f);
                hungerFillRect.offsetMin = Vector2.zero;
                hungerFillRect.offsetMax = Vector2.zero;

                // Hunger Text overlay
                GameObject hungerTextObj = new GameObject("HungerText");
                hungerTextObj.transform.SetParent(hungerBarObj.transform, false);

                _hungerTextText = hungerTextObj.AddComponent<TMPro.TextMeshProUGUI>();
                _hungerTextText.fontSize = 14f;
                _hungerTextText.color = Color.white;
                _hungerTextText.fontStyle = TMPro.FontStyles.Bold;
                _hungerTextText.alignment = TMPro.TextAlignmentOptions.Center;

                RectTransform hungerTextRect = hungerTextObj.GetComponent<RectTransform>();
                hungerTextRect.anchorMin = Vector2.zero;
                hungerTextRect.anchorMax = Vector2.one;
                hungerTextRect.offsetMin = Vector2.zero;
                hungerTextRect.offsetMax = Vector2.zero;

                // 2.3 Shift Ability Indicator
                GameObject shiftObj = new GameObject("ShiftSkillText");
                shiftObj.transform.SetParent(container.transform, false);
                _shiftSkillText = shiftObj.AddComponent<TMPro.TextMeshProUGUI>();
                _shiftSkillText.fontSize = 12f;
                _shiftSkillText.fontStyle = TMPro.FontStyles.Bold;
                _shiftSkillText.color = new Color(0.75f, 0.52f, 0.99f, 1f);
                _shiftSkillText.alignment = TMPro.TextAlignmentOptions.Left;
                RectTransform shiftRect = shiftObj.GetComponent<RectTransform>();
                shiftRect.anchorMin = new Vector2(0.05f, 0.28f);
                shiftRect.anchorMax = new Vector2(0.95f, 0.42f);
                shiftRect.offsetMin = Vector2.zero;
                shiftRect.offsetMax = Vector2.zero;

                // 2.4 Weapon Icon
                GameObject wpnObj = new GameObject("ProceduralWeaponImage");
                wpnObj.transform.SetParent(container.transform, false);
                _weaponImage = wpnObj.AddComponent<UnityEngine.UI.Image>();
                _weaponImage.preserveAspect = true;
                RectTransform wpnRect = wpnObj.GetComponent<RectTransform>();
                wpnRect.anchorMin = new Vector2(0.05f, 0.04f);
                wpnRect.anchorMax = new Vector2(0.05f, 0.04f);
                wpnRect.pivot = new Vector2(0f, 0f);
                wpnRect.anchoredPosition = Vector2.zero;
                wpnRect.sizeDelta = new Vector2(36f, 36f);

                // 2.5 Ammo Icon
                GameObject ammoIconObj = new GameObject("ProceduralAmmoImage");
                ammoIconObj.transform.SetParent(container.transform, false);
                _ammoImage = ammoIconObj.AddComponent<UnityEngine.UI.Image>();
                _ammoImage.preserveAspect = true;
                RectTransform aIconRect = ammoIconObj.GetComponent<RectTransform>();
                aIconRect.anchorMin = new Vector2(0.18f, 0.05f);
                aIconRect.anchorMax = new Vector2(0.18f, 0.05f);
                aIconRect.pivot = new Vector2(0f, 0f);
                aIconRect.anchoredPosition = Vector2.zero;
                aIconRect.sizeDelta = new Vector2(28f, 28f);

                // 2.6 Ammo Text
                GameObject ammoObj = new GameObject("AmmoTextHUD");
                ammoObj.transform.SetParent(container.transform, false);

                RectTransform ammoRect = ammoObj.AddComponent<RectTransform>();
                ammoRect.anchorMin = new Vector2(0.30f, 0.04f);
                ammoRect.anchorMax = new Vector2(0.95f, 0.24f);
                ammoRect.offsetMin = Vector2.zero;
                ammoRect.offsetMax = Vector2.zero;

                _ammoText = ammoObj.AddComponent<TMPro.TextMeshProUGUI>();
                _ammoText.fontSize = 20f;
                _ammoText.color = Color.white;
                _ammoText.fontStyle = TMPro.FontStyles.Bold;
                _ammoText.alignment = TMPro.TextAlignmentOptions.Left;
            }
        }

        private void ResolveWeaponAndAmmoImages()
        {
            _weaponImage = weaponImage;
            _ammoImage = ammoImage;

            // Smart detection: In case user dragged the GameObject named "Ammo" into weaponImage
            // and "Weapon" into ammoImage in the Inspector, auto-swap them to match intended targets!
            if (weaponImage != null && ammoImage != null)
            {
                string wName = weaponImage.gameObject.name.ToLower();
                string aName = ammoImage.gameObject.name.ToLower();

                if (wName.Contains("ammo") && aName.Contains("weapon"))
                {
                    _weaponImage = ammoImage;
                    _ammoImage = weaponImage;
                    Debug.Log("[PlayerHUD] Auto-corrected swapped Weapon and Ammo images based on GameObject names.");
                }
            }
        }

        private void UpdateHUD()
        {
            if (player == null) return;

            // 1. Update Health Bar
            Health pHealth = _cachedPlayerHealth != null ? _cachedPlayerHealth : (_cachedPlayerHealth = player.PlayerHealth ?? player.GetComponent<Health>());
            if (pHealth != null)
            {
                float ratio = pHealth.MaxHealth > 0f ? Mathf.Clamp01(pHealth.CurrentHealth / pHealth.MaxHealth) : 0f;

                if (_hpBarSlider != null)
                {
                    if (!Mathf.Approximately(_hpBarSlider.maxValue, pHealth.MaxHealth)) _hpBarSlider.maxValue = pHealth.MaxHealth;
                    if (Mathf.Abs(_hpBarSlider.value - pHealth.CurrentHealth) > 0.05f) _hpBarSlider.value = pHealth.CurrentHealth;
                }
                else if (_hpBarFill != null)
                {
                    if (_hpBarFill.type == UnityEngine.UI.Image.Type.Filled)
                    {
                        if (Mathf.Abs(_hpBarFill.fillAmount - ratio) > 0.002f) _hpBarFill.fillAmount = ratio;
                    }
                    else
                    {
                        _hpBarFill.rectTransform.localScale = new Vector3(ratio, 1f, 1f);
                    }
                }

                if (_hpText != null)
                {
                    int hpCur = Mathf.RoundToInt(pHealth.CurrentHealth);
                    int hpMax = Mathf.RoundToInt(pHealth.MaxHealth);
                    if (hpCur != _lastHpCur || hpMax != _lastHpMax)
                    {
                        _lastHpCur = hpCur;
                        _lastHpMax = hpMax;
                        _hpText.text = $"HP: {hpCur} / {hpMax}";
                    }
                }
            }

            // 2. Update Hunger Bar
            float hungerRatio = player.MaxHunger > 0f ? Mathf.Clamp01(player.CurrentHunger / player.MaxHunger) : 0f;
            if (_hungerSlider != null)
            {
                if (!Mathf.Approximately(_hungerSlider.maxValue, player.MaxHunger)) _hungerSlider.maxValue = player.MaxHunger;
                if (Mathf.Abs(_hungerSlider.value - player.CurrentHunger) > 0.05f) _hungerSlider.value = player.CurrentHunger;
            }
            else if (_hungerBarFill != null)
            {
                if (_hungerBarFill.type == UnityEngine.UI.Image.Type.Filled)
                {
                    if (Mathf.Abs(_hungerBarFill.fillAmount - hungerRatio) > 0.002f) _hungerBarFill.fillAmount = hungerRatio;
                }
                else
                {
                    _hungerBarFill.rectTransform.localScale = new Vector3(hungerRatio, 1f, 1f);
                }
            }

            if (_hungerTextText != null)
            {
                int hCur = Mathf.RoundToInt(player.CurrentHunger);
                int hMax = Mathf.RoundToInt(player.MaxHunger);
                if (hCur != _lastHungerCur || hMax != _lastHungerMax)
                {
                    _lastHungerCur = hCur;
                    _lastHungerMax = hMax;
                    _hungerTextText.text = $"HUNGER: {hCur} / {hMax}";
                }
            }

            // 2.5 Update Sanity Bar (Brain / Eye Slider)
            float sanityRatio = player.MaxSanity > 0f ? Mathf.Clamp01(player.CurrentSanity / player.MaxSanity) : 0f;
            if (_sanitySlider != null)
            {
                if (!Mathf.Approximately(_sanitySlider.maxValue, player.MaxSanity)) _sanitySlider.maxValue = player.MaxSanity;
                if (Mathf.Abs(_sanitySlider.value - player.CurrentSanity) > 0.05f) _sanitySlider.value = player.CurrentSanity;
            }
            else if (_sanityBarFill != null)
            {
                if (_sanityBarFill.type == UnityEngine.UI.Image.Type.Filled)
                {
                    if (Mathf.Abs(_sanityBarFill.fillAmount - sanityRatio) > 0.002f) _sanityBarFill.fillAmount = sanityRatio;
                }
                else
                {
                    _sanityBarFill.rectTransform.localScale = new Vector3(sanityRatio, 1f, 1f);
                }
            }

            if (_sanityText != null)
            {
                int sCur = Mathf.RoundToInt(player.CurrentSanity);
                int sMax = Mathf.RoundToInt(player.MaxSanity);
                if (sCur != _lastSanityCur || sMax != _lastSanityMax)
                {
                    _lastSanityCur = sCur;
                    _lastSanityMax = sMax;
                    _sanityText.text = $"SANITY: {sCur} / {sMax}";
                }
            }

            // 2.7 Update Water Bar (Thirst / Hydration)
            float waterRatio = player.MaxWater > 0f ? Mathf.Clamp01(player.CurrentWater / player.MaxWater) : 0f;
            if (_waterSlider != null)
            {
                if (!Mathf.Approximately(_waterSlider.maxValue, player.MaxWater)) _waterSlider.maxValue = player.MaxWater;
                if (Mathf.Abs(_waterSlider.value - player.CurrentWater) > 0.05f) _waterSlider.value = player.CurrentWater;
            }
            else if (_waterBarFill != null)
            {
                if (_waterBarFill.type == UnityEngine.UI.Image.Type.Filled)
                {
                    if (Mathf.Abs(_waterBarFill.fillAmount - waterRatio) > 0.002f) _waterBarFill.fillAmount = waterRatio;
                }
                else
                {
                    _waterBarFill.rectTransform.localScale = new Vector3(waterRatio, 1f, 1f);
                }
            }

            if (_waterText != null)
            {
                int wCur = Mathf.RoundToInt(player.CurrentWater);
                int wMax = Mathf.RoundToInt(player.MaxWater);
                if (wCur != _lastWaterCur || wMax != _lastWaterMax)
                {
                    _lastWaterCur = wCur;
                    _lastWaterMax = wMax;
                    _waterText.text = $"WATER: {wCur} / {wMax}";
                }
            }

            // 3. Update Weapon & Ammo Visuals
            UpdateWeaponAndAmmoVisuals();

            // 4. Update Character Badge & Shift Ability (only rebuild badge string when operative changes)
            if (_charBadgeText != null && player.ActiveCharacterData != null)
            {
                string charId = player.ActiveCharacterData.characterName;
                if (!string.Equals(_lastCharBadgeId, charId, System.StringComparison.Ordinal))
                {
                    _lastCharBadgeId = charId;
                    string hex = ColorUtility.ToHtmlStringRGB(player.ActiveCharacterData.themeColor);
                    _charBadgeText.text = $"<color=#{hex}><b>[{player.ActiveCharacterData.characterName.ToUpper()}]</b></color> <size=11>{player.ActiveCharacterData.roleCategory.ToUpper()}</size>";
                }
            }

            UpdateShiftAbilityDisplay();
        }

        private void UpdateWeaponAndAmmoVisuals()
        {
            if (player == null) return;

            int mode;
            string currentWeaponName = "";
            string currentAmmoType = "";
            int mag = 0;
            int reserve = 0;
            bool reloading = false;
            int consumableCount = 0;

            if (player.IsHoldingConsumable)
            {
                mode = 1;
                currentWeaponName = player.HeldConsumableName ?? "";
                PlayerInventory inv = _cachedPlayerInventory != null ? _cachedPlayerInventory : (_cachedPlayerInventory = player.GetComponent<PlayerInventory>());
                consumableCount = inv != null ? inv.GetItemCount(currentWeaponName) : 0;
            }
            else if (player.IsHoldingMelee)
            {
                mode = 2;
                currentWeaponName = (player.CurrentMeleeWeapon != null && !string.IsNullOrEmpty(player.CurrentMeleeWeapon.weaponName))
                    ? player.CurrentMeleeWeapon.weaponName
                    : (player.CurrentMeleeWeaponName ?? "");
            }
            else if (player.CurrentWeapon != null && !string.IsNullOrEmpty(player.CurrentWeapon.weaponName))
            {
                mode = 3;
                currentWeaponName = player.CurrentWeapon.weaponName;
                currentAmmoType = player.CurrentWeapon.ammoType;
                mag = player.CurrentMagazine;
                reserve = player.CurrentReserveAmmo;
                reloading = player.IsReloading;
            }
            else
            {
                mode = 0;
            }

            bool weaponIdentityChanged = mode != _lastWeaponMode || !string.Equals(currentWeaponName, _lastWeaponName, System.StringComparison.Ordinal);
            bool ammoStateChanged = weaponIdentityChanged ||
                                    mag != _lastMag ||
                                    reserve != _lastReserve ||
                                    reloading != _lastReloading ||
                                    consumableCount != _lastConsumableCount;

            if (!ammoStateChanged) return;

            _lastWeaponMode = mode;
            _lastWeaponName = currentWeaponName;
            _lastMag = mag;
            _lastReserve = reserve;
            _lastReloading = reloading;
            _lastConsumableCount = consumableCount;

            // Only re-resolve weapon & ammo icons when equipped weapon changes
            if (weaponIdentityChanged)
            {
                Sprite weaponSprite = null;
                Sprite ammoSprite = null;

                if (mode == 1)
                {
                    if (!string.IsNullOrEmpty(currentWeaponName) && ItemDatabase.Instance != null)
                    {
                        ItemData cData = ItemDatabase.Instance.GetItemByName(currentWeaponName);
                        if (cData != null) weaponSprite = cData.icon;
                    }
                }
                else if (mode == 2)
                {
                    if (player.CurrentMeleeWeapon != null) weaponSprite = player.CurrentMeleeWeapon.icon;
                }
                else if (mode == 3 && player.CurrentWeapon != null)
                {
                    weaponSprite = player.CurrentWeapon.icon;
                }

                if (weaponSprite == null && !string.IsNullOrEmpty(currentWeaponName) && ItemDatabase.Instance != null)
                {
                    ItemData wData = ItemDatabase.Instance.GetItemByName(currentWeaponName);
                    if (wData != null) weaponSprite = wData.icon;
                }

                if (mode == 3 && player.IsHoldingRanged && player.CurrentWeapon != null)
                {
                    if (string.IsNullOrEmpty(currentAmmoType))
                    {
                        if (currentWeaponName.IndexOf("rifl", System.StringComparison.OrdinalIgnoreCase) >= 0) currentAmmoType = "Rifle Ammo";
                        else if (currentWeaponName.IndexOf("shot", System.StringComparison.OrdinalIgnoreCase) >= 0) currentAmmoType = "Shotgun Ammo";
                        else currentAmmoType = "Pistol Ammo";
                    }

                    if (!string.IsNullOrEmpty(currentAmmoType) && ItemDatabase.Instance != null)
                    {
                        ItemData aData = ItemDatabase.Instance.GetItemByName(currentAmmoType);
                        if (aData != null)
                        {
                            ammoSprite = aData.icon;
                        }
                        else
                        {
                            ItemData genericAmmo = ItemDatabase.Instance.GetItemByName("Ammo");
                            if (genericAmmo != null) ammoSprite = genericAmmo.icon;
                        }
                    }
                }

                _lastWeaponSprite = weaponSprite;
                _lastAmmoSprite = ammoSprite;

                if (_weaponImage != null)
                {
                    if (weaponSprite != null)
                    {
                        _weaponImage.sprite = weaponSprite;
                        _weaponImage.enabled = true;
                        _weaponImage.preserveAspect = true;
                        _weaponImage.color = Color.white;
                    }
                    else
                    {
                        _weaponImage.enabled = false;
                    }
                }

                if (_ammoImage != null)
                {
                    if (ammoSprite != null && player.IsHoldingRanged)
                    {
                        _ammoImage.sprite = ammoSprite;
                        _ammoImage.enabled = true;
                        _ammoImage.preserveAspect = true;
                        _ammoImage.color = Color.white;
                    }
                    else
                    {
                        _ammoImage.enabled = false;
                    }
                }
            }

            // Update Ammo / Weapon Text HUD (only reached when state actually changed!)
            if (_ammoText != null)
            {
                if (mode == 1)
                {
                    _ammoText.text = $"<color=#ffeb3b>x{consumableCount}</color> <color=#cfd8dc>USE</color>";
                }
                else if (mode == 2)
                {
                    string meleeName = showWeaponName ? $"{currentWeaponName.ToUpper()}: " : "";
                    _ammoText.text = $"{meleeName}<color=#a0e0a0>MELEE</color>";
                }
                else if (mode == 3)
                {
                    string weaponPrefix = showWeaponName ? $"{currentWeaponName.ToUpper()}: " : "";
                    if (reloading)
                    {
                        _ammoText.text = $"{weaponPrefix}<color=yellow>RELOAD...</color> (<color=#cfd8dc>{reserve}</color>)";
                    }
                    else
                    {
                        _ammoText.text = $"{weaponPrefix}<color=#00e5ff>{mag}</color> / <color=#cfd8dc>{reserve}</color>";
                    }
                }
                else
                {
                    _ammoText.text = "<color=gray>-</color>";
                }
            }
        }

        private bool _isShowingGameOver = false;

        private bool ShouldSuppressGameOverForOnlineCoop()
        {
            PlayerController local = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? player ?? PlayerController.Instance;
            if (local != null && local.ShouldSuppressGameOverForCoop())
            {
                return true;
            }
            if (local != null && local.IsDowned && !TheLastEmpire.Network.PlayerRegistry.AreAllPlayersDeadOrDowned())
            {
                return true;
            }
            return false;
        }

        private void ShowDeathResultScreen()
        {
            if (_deathScreenShown || _isShowingGameOver) return;

            if (TheLastEmpire.Network.EmpireNetworkManager.IsMultiplayer)
            {
                // รอ 1 เฟรมให้ PlayerController.HandlePlayerDeath() ตัดสินใจเข้าโหมด Downed หรือ Party Wipe เสร็จก่อนเสมอ
                StartCoroutine(CoopDeathCheckNextFrameCoroutine());
                return;
            }

            _deathScreenShown = true;
            _isShowingGameOver = true;
            StartCoroutine(DeathSequenceCoroutine());
        }

        /// <summary>
        /// เรียกเมื่อทั้งปาร์ตี้ในโหมด Co-op ล้ม/ตายครบทุกคนแล้วจริงๆ (Party Wipe)
        /// </summary>
        public void TriggerCoopPartyWipeGameOver()
        {
            ShowCoopPartyWipeGameOver();
        }

        private System.Collections.IEnumerator CoopDeathCheckNextFrameCoroutine()
        {
            yield return null;
            if (_deathScreenShown) yield break;

            if (player != null && player.IsDowned)
            {
                yield break;
            }

            int otherAlive = TheLastEmpire.Network.PlayerRegistry.GetOtherAliveAndUpPlayerCount(player);
            bool partyWiped = TheLastEmpire.Network.EmpireNetworkManager.Instance != null &&
                              TheLastEmpire.Network.EmpireNetworkManager.Instance.HasTriggeredPartyWipe;

            if (otherAlive > 0 && !partyWiped)
            {
                ShowCoopWaitingForSquadBanner();
                PlayerController aliveAlly = TheLastEmpire.Network.PlayerRegistry.GetFirstAliveAndUpPlayer(player);
                if (aliveAlly != null && CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.SetTemporaryTarget(aliveAlly.transform, 0.35f);
                }
                yield break;
            }

            TheLastEmpire.Network.EmpireNetworkManager.Instance?.NotifyPartyWipe();
            ShowCoopPartyWipeGameOver();
        }

        public void HideCoopWaitingBanner()
        {
            if (_coopSpectateBanner != null)
            {
                _coopSpectateBanner.SetActive(false);
            }
            CameraFollow.Instance?.ResetTarget(0.25f);
        }

        public void ShowCoopPartyWipeGameOver()
        {
            if (_deathScreenShown) return;
            _deathScreenShown = true;

            if (_coopSpectateBanner != null)
            {
                _coopSpectateBanner.SetActive(false);
            }
            CameraFollow.Instance?.ResetTarget(0.25f);

            StartCoroutine(DeathSequenceCoroutine());
        }

        public void ShowCoopWaitingForSquadBanner(string customMessage = null)
        {
            string message = string.IsNullOrEmpty(customMessage)
                ? "<color=#FF5555>YOU ARE DOWN</color>  |  SPECTATING SQUAD - WAITING FOR SURVIVORS..."
                : customMessage;

            if (_coopSpectateBanner != null)
            {
                _coopSpectateBanner.SetActive(true);
                TMPro.TextMeshProUGUI existingTxt = _coopSpectateBanner.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                if (existingTxt != null) existingTxt.text = message;
                return;
            }

            Canvas hudCanvas = Object.FindFirstObjectByType<Canvas>();
            if (hudCanvas == null) return;

            _coopSpectateBanner = new GameObject("CoopWaitingForSquadBanner");
            _coopSpectateBanner.layer = 5;
            _coopSpectateBanner.transform.SetParent(hudCanvas.transform, false);

            UnityEngine.UI.Image bg = _coopSpectateBanner.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.08f, 0.04f, 0.04f, 0.85f);

            RectTransform rt = _coopSpectateBanner.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            rt.sizeDelta = new Vector2(680f, 56f);

            GameObject txtObj = new GameObject("BannerText");
            txtObj.layer = 5;
            txtObj.transform.SetParent(_coopSpectateBanner.transform, false);
            TMPro.TextMeshProUGUI txt = txtObj.AddComponent<TMPro.TextMeshProUGUI>();
            txt.text = message;
            txt.fontSize = 20f;
            txt.fontStyle = TMPro.FontStyles.Bold;
            txt.color = Color.white;
            txt.alignment = TMPro.TextAlignmentOptions.Center;

            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(12f, 4f);
            txtRt.offsetMax = new Vector2(-12f, -4f);
        }

        private void ConfigureCoopRetryButtonState(UnityEngine.UI.Button targetRetryBtn)
        {
            if (targetRetryBtn == null) return;

            bool isClientOnly = TheLastEmpire.Network.EmpireNetworkManager.IsOnlineClient;
            bool isHostOnline = TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost;

            targetRetryBtn.interactable = !isClientOnly;

            TMPro.TMP_Text label = targetRetryBtn.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label != null)
            {
                if (isClientOnly)
                {
                    label.text = "Waiting for Host...";
                    label.color = new Color(0.75f, 0.78f, 0.82f, 0.85f);
                }
                else if (isHostOnline)
                {
                    label.text = "Retry (All)";
                    label.color = Color.white;
                }
                else
                {
                    label.text = "Retry";
                    label.color = Color.white;
                }
            }
        }

        private System.Collections.IEnumerator DeathSequenceCoroutine()
        {
            // ห้ามหยุด Time.timeScale ในโหมด Online เพื่อไม่ให้ Network ค้าง
            if (pauseGameOnDeath && !TheLastEmpire.Network.EmpireNetworkManager.IsOnline)
            {
                Time.timeScale = 0f;
            }

            // รอสักแป๊บหนึ่งโดยที่เกมยังเล่นต่อไปเรื่อยๆ ให้เห็นจังหวะตัวละครล้ม/ซอมบี้รุม
            if (deathDelayBeforeFade > 0f)
            {
                yield return new WaitForSeconds(deathDelayBeforeFade);
            }

            // เช็กซ้ำอีกครั้งก่อนเปิดแผง GameOver (เผื่อระหว่างรอมีเพื่อนชุบหรือยังรอดอยู่ในโหมด Online)
            if (ShouldSuppressGameOverForOnlineCoop())
            {
                _isShowingGameOver = false;
                yield break;
            }

            // 2. จัดเตรียม CanvasGroup สำหรับ Fade In
            CanvasGroup canvasGroup = null;
            UnityEngine.UI.Button activeRetryBtn = retryButton;

            if (gameOverPanel != null)
            {
                canvasGroup = gameOverPanel.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = gameOverPanel.AddComponent<CanvasGroup>();
                }

                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                gameOverPanel.SetActive(true);

                if (daysSurvivedText != null)
                {
                    int survivedDays = DayNightManager.Instance != null ? DayNightManager.Instance.DayCount : 1;
                    string coopNote = TheLastEmpire.Network.EmpireNetworkManager.IsOnlineClient
                        ? "\n<size=75%><color=#FACC15>Waiting for Room Host to Retry...</color></size>"
                        : (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost
                            ? "\n<size=75%><color=#4ADE80>Squad Wiped - Press Retry to restart everyone</color></size>"
                            : "");
                    daysSurvivedText.text = $"You survived: <color=yellow>{survivedDays}</color> Days{coopNote}";
                }

                ConfigureCoopRetryButtonState(activeRetryBtn);
            }
            else
            {
                Canvas hudCanvas = Object.FindFirstObjectByType<Canvas>();
                if (hudCanvas != null)
                {
                    GameObject resultPanel = BuildProceduralDeathScreen(hudCanvas);
                    canvasGroup = resultPanel.GetComponent<CanvasGroup>();
                    if (canvasGroup == null)
                    {
                        canvasGroup = resultPanel.AddComponent<CanvasGroup>();
                    }
                    canvasGroup.alpha = 0f;
                    canvasGroup.interactable = false;
                    canvasGroup.blocksRaycasts = false;
                }
            }

            // 3. ค่อยๆ Fade ขึ้น GameOver Screen อย่างนุ่มนวล
            if (canvasGroup != null)
            {
                float elapsed = 0f;
                float duration = Mathf.Max(0.05f, gameOverFadeDuration);

                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    canvasGroup.alpha = Mathf.Clamp01(elapsed / duration);
                    yield return null;
                }

                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        private GameObject BuildProceduralDeathScreen(Canvas hudCanvas)
        {
            // Fullscreen panel container
            GameObject resultPanel = new GameObject("DeathResultScreen");
            resultPanel.transform.SetParent(hudCanvas.transform, false);

            RectTransform rect = resultPanel.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            // Dark semi-transparent background
            UnityEngine.UI.Image bg = resultPanel.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.05f, 0.05f, 0.08f, 0.92f);

            // Title "GAME OVER"
            GameObject titleObj = new GameObject("GameOverTitle");
            titleObj.transform.SetParent(resultPanel.transform, false);
            TMPro.TextMeshProUGUI titleText = titleObj.AddComponent<TMPro.TextMeshProUGUI>();
            titleText.text = "<color=red>GAME OVER</color>";
            titleText.fontSize = 54f;
            titleText.fontStyle = TMPro.FontStyles.Bold;
            titleText.alignment = TMPro.TextAlignmentOptions.Center;
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchoredPosition = new Vector2(0f, 100f);
            titleRect.sizeDelta = new Vector2(400f, 80f);

            // Surviving days text
            GameObject daysObj = new GameObject("DaysSurvivedText");
            daysObj.transform.SetParent(resultPanel.transform, false);
            TMPro.TextMeshProUGUI daysText = daysObj.AddComponent<TMPro.TextMeshProUGUI>();
            int days = DayNightManager.Instance != null ? DayNightManager.Instance.DayCount : 1;
            daysText.text = $"You survived: <color=yellow>{days}</color> Days";
            daysText.fontSize = 28f;
            daysText.alignment = TMPro.TextAlignmentOptions.Center;
            RectTransform daysRect = daysObj.GetComponent<RectTransform>();
            daysRect.anchoredPosition = new Vector2(0f, 20f);
            daysRect.sizeDelta = new Vector2(400f, 50f);

            // Retry Button container
            GameObject buttonObj = new GameObject("RetryButton");
            buttonObj.transform.SetParent(resultPanel.transform, false);
            RectTransform btnRect = buttonObj.AddComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(180f, 50f);
            btnRect.anchoredPosition = new Vector2(-100f, -60f);

            UnityEngine.UI.Image btnImg = buttonObj.AddComponent<UnityEngine.UI.Image>();
            btnImg.color = new Color(0.15f, 0.15f, 0.2f, 1f);

            // Highlight border for button
            GameObject btnBorder = new GameObject("BtnBorder");
            btnBorder.transform.SetParent(buttonObj.transform, false);
            UnityEngine.UI.Image borderImg = btnBorder.AddComponent<UnityEngine.UI.Image>();
            borderImg.color = new Color(0f, 0.9f, 1f, 0.4f);
            RectTransform borderRect = btnBorder.GetComponent<RectTransform>();
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = new Vector2(-2f, -2f);
            borderRect.offsetMax = new Vector2(2f, 2f);
            btnBorder.transform.SetAsFirstSibling();

            UnityEngine.UI.Button btn = buttonObj.AddComponent<UnityEngine.UI.Button>();
            btn.onClick.AddListener(RetryGame);

            // Button text
            GameObject btnTextObj = new GameObject("RetryText");
            btnTextObj.transform.SetParent(buttonObj.transform, false);
            TMPro.TextMeshProUGUI btnText = btnTextObj.AddComponent<TMPro.TextMeshProUGUI>();
            btnText.text = "Retry";
            btnText.fontSize = 22f;
            btnText.color = Color.white;
            btnText.fontStyle = TMPro.FontStyles.Bold;
            btnText.alignment = TMPro.TextAlignmentOptions.Center;
            RectTransform btnTextRect = btnTextObj.GetComponent<RectTransform>();
            btnTextRect.anchorMin = Vector2.zero;
            btnTextRect.anchorMax = Vector2.one;
            btnTextRect.offsetMin = Vector2.zero;
            btnTextRect.offsetMax = Vector2.zero;

            ConfigureCoopRetryButtonState(btn);

            // Main Menu Button container
            GameObject menuButtonObj = new GameObject("MainMenuButton");
            menuButtonObj.transform.SetParent(resultPanel.transform, false);
            RectTransform menuBtnRect = menuButtonObj.AddComponent<RectTransform>();
            menuBtnRect.sizeDelta = new Vector2(180f, 50f);
            menuBtnRect.anchoredPosition = new Vector2(100f, -60f);

            UnityEngine.UI.Image menuBtnImg = menuButtonObj.AddComponent<UnityEngine.UI.Image>();
            menuBtnImg.color = new Color(0.15f, 0.15f, 0.2f, 1f);

            GameObject menuBtnBorder = new GameObject("BtnBorder");
            menuBtnBorder.transform.SetParent(menuButtonObj.transform, false);
            UnityEngine.UI.Image menuBorderImg = menuBtnBorder.AddComponent<UnityEngine.UI.Image>();
            menuBorderImg.color = new Color(1f, 0.6f, 0.1f, 0.4f);
            RectTransform menuBorderRect = menuBtnBorder.GetComponent<RectTransform>();
            menuBorderRect.anchorMin = Vector2.zero;
            menuBorderRect.anchorMax = Vector2.one;
            menuBorderRect.offsetMin = new Vector2(-2f, -2f);
            menuBorderRect.offsetMax = new Vector2(2f, 2f);
            menuBtnBorder.transform.SetAsFirstSibling();

            UnityEngine.UI.Button menuBtn = menuButtonObj.AddComponent<UnityEngine.UI.Button>();
            menuBtn.onClick.AddListener(ReturnToMainMenu);

            GameObject menuBtnTextObj = new GameObject("MenuText");
            menuBtnTextObj.transform.SetParent(menuButtonObj.transform, false);
            TMPro.TextMeshProUGUI menuBtnText = menuBtnTextObj.AddComponent<TMPro.TextMeshProUGUI>();
            menuBtnText.text = "Main Menu";
            menuBtnText.fontSize = 22f;
            menuBtnText.color = Color.white;
            menuBtnText.fontStyle = TMPro.FontStyles.Bold;
            menuBtnText.alignment = TMPro.TextAlignmentOptions.Center;
            RectTransform menuBtnTextRect = menuBtnTextObj.GetComponent<RectTransform>();
            menuBtnTextRect.anchorMin = Vector2.zero;
            menuBtnTextRect.anchorMax = Vector2.one;
            menuBtnTextRect.offsetMin = Vector2.zero;
            menuBtnTextRect.offsetMax = Vector2.zero;

            return resultPanel;
        }

        public void ReturnToMainMenu()
        {
            GameManager.ResetAllGameplayStateForRetry();

            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnline)
            {
                TheLastEmpire.Network.EmpireNetworkManager.Instance?.DisconnectSession();
            }

            if (GameManager.Instance != null) Destroy(GameManager.Instance.gameObject);
            if (WorldMapManager.Instance != null) Destroy(WorldMapManager.Instance.gameObject);
            if (DayNightManager.Instance != null) Destroy(DayNightManager.Instance.gameObject);
            if (InventoryUI.Instance != null) Destroy(InventoryUI.Instance.gameObject);

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }

        public void RetryGame()
        {
            // กันการกด Retry ในโหมด Online ขณะที่ยังมีเพื่อนรอดชีวิตอยู่
            if (ShouldSuppressGameOverForOnlineCoop())
            {
                Debug.LogWarning("[PlayerHUD] Retry blocked in Online Co-op while teammates are still alive!");
                return;
            }

            // ในโหมด Co-op ออนไลน์: เฉพาะหัวห้อง (Host) เท่านั้นที่กด Retry เพื่อรีสตาร์ททั้งห้องพร้อมกันได้
            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineClient)
            {
                return;
            }

            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost &&
                TheLastEmpire.Network.EmpireNetworkManager.Instance != null)
            {
                _isShowingGameOver = false;
                _deathScreenShown = false;
                TheLastEmpire.Network.EmpireNetworkManager.Instance.HostRetryMatch(randomizeSeedOnRetry);
                return;
            }

            _isShowingGameOver = false;
            _deathScreenShown = false;

            // เคลียร์สถานะทั้งหมดของรอบก่อนหน้าให้สะอาดหมดจด (Artifact, Inventory, QuickSlots, Buildings, Weather, Boss, Cheats, UI)
            GameManager.ResetAllGameplayStateForRetry();

            // Reset stage/exploration metrics
            if (WorldMapManager.Instance != null && WorldMapManager.Instance.MapGenerator != null)
            {
                WorldMapManager.Instance.ResetMapProgression();

                int seedToUse = randomizeSeedOnRetry 
                    ? Random.Range(1000, 99999) 
                    : WorldMapManager.Instance.MapGenerator.seed;

                // Re-initialize map progression at safe spawn point
                WorldMapManager.Instance.StartNewGame(seedToUse);
            }

            // Reload the current active scene
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            );
        }

        // =========================================================================
        //  Amnesia Awakening Monologue Routine
        // =========================================================================
        private System.Collections.IEnumerator ShowAmnesiaWakingRoutine()
        {
            if (player == null) yield break;

            CharacterData charData = player.ActiveCharacterData;
            if (charData == null)
            {
                charData = CharacterManager.GetSelectedCharacter();
            }
            if (charData == null) yield break;

            Canvas hudCanvas = Object.FindFirstObjectByType<Canvas>();
            if (hudCanvas == null) yield break;

            GameObject bannerObj = awakeningBanner;
            bool isCustomBanner = (bannerObj != null);
            bool isInstantiated = false;

            // 1. Try finding in scene if not assigned
            if (bannerObj == null)
            {
                Transform found = hudCanvas.transform.Find("AwakeningBanner_HUD") 
                               ?? hudCanvas.transform.Find("AmnesiaAwakeningBanner")
                               ?? hudCanvas.transform.Find("AwakeningBanner");
                if (found != null)
                {
                    bannerObj = found.gameObject;
                    isCustomBanner = true;
                }
            }

            // 2. Try loading from Addressables (or Resources fallback) if still null
            if (bannerObj == null)
            {
                GameObject prefab = AddressableManager.LoadAsset<GameObject>("Prefabs/UI/AmnesiaAwakeningBanner");
                if (prefab != null)
                {
                    bannerObj = Instantiate(prefab, hudCanvas.transform, false);
                    isCustomBanner = true;
                    isInstantiated = true;
                }
            }

            CanvasGroup bannerGroup = awakeningCanvasGroup;
            TMPro.TMP_Text titleText = awakeningTitleText;
            TMPro.TMP_Text subText = awakeningSubtitleText;
            TMPro.TMP_Text clueText = awakeningQuoteText;

            if (isCustomBanner && bannerObj != null)
            {
                bannerObj.SetActive(true);

                if (bannerGroup == null)
                {
                    bannerGroup = bannerObj.GetComponent<CanvasGroup>();
                    if (bannerGroup == null) bannerGroup = bannerObj.AddComponent<CanvasGroup>();
                }

                // Auto-hook texts if not explicitly assigned
                if (titleText == null || subText == null || clueText == null)
                {
                    TMPro.TMP_Text[] allTexts = bannerObj.GetComponentsInChildren<TMPro.TMP_Text>(true);
                    foreach (var t in allTexts)
                    {
                        string lower = t.gameObject.name.ToLower();
                        if (titleText == null && lower.Contains("title")) titleText = t;
                        else if (subText == null && (lower.Contains("sub") || lower.Contains("role") || lower.Contains("desc"))) subText = t;
                        else if (clueText == null && (lower.Contains("quote") || lower.Contains("clue") || lower.Contains("msg") || lower.Contains("text"))) clueText = t;
                    }
                }
            }
            else
            {
                // Procedural Fallback (Clean Dark Sci-Fi Window)
                bannerObj = new GameObject("AmnesiaAwakeningBanner");
                bannerObj.transform.SetParent(hudCanvas.transform, false);
                isInstantiated = true;

                RectTransform bannerRect = bannerObj.AddComponent<RectTransform>();
                bannerRect.anchorMin = new Vector2(0.5f, 1f);
                bannerRect.anchorMax = new Vector2(0.5f, 1f);
                bannerRect.pivot = new Vector2(0.5f, 1f);
                bannerRect.anchoredPosition = new Vector2(0f, -30f);
                bannerRect.sizeDelta = new Vector2(760f, 125f);

                bannerGroup = bannerObj.AddComponent<CanvasGroup>();

                // Translucent dark glass background (No solid border covering it)
                UnityEngine.UI.Image bgImg = bannerObj.AddComponent<UnityEngine.UI.Image>();
                bgImg.color = new Color(0.05f, 0.07f, 0.12f, 0.90f);
                bgImg.raycastTarget = false;

                // Header Title
                GameObject titleObj = new GameObject("Title");
                titleObj.transform.SetParent(bannerObj.transform, false);
                titleText = titleObj.AddComponent<TMPro.TextMeshProUGUI>();
                titleText.fontSize = 15;
                titleText.fontStyle = TMPro.FontStyles.Bold;
                titleText.alignment = TMPro.TextAlignmentOptions.Center;
                titleText.raycastTarget = false;
                RectTransform tRect = titleObj.GetComponent<RectTransform>();
                tRect.anchorMin = new Vector2(0f, 1f);
                tRect.anchorMax = new Vector2(1f, 1f);
                tRect.pivot = new Vector2(0.5f, 1f);
                tRect.anchoredPosition = new Vector2(0f, -10f);
                tRect.sizeDelta = new Vector2(720f, 22f);

                // Subtitle
                GameObject subObj = new GameObject("Subtitle");
                subObj.transform.SetParent(bannerObj.transform, false);
                subText = subObj.AddComponent<TMPro.TextMeshProUGUI>();
                subText.fontSize = 11;
                subText.color = new Color(0.7f, 0.8f, 0.9f, 0.8f);
                subText.alignment = TMPro.TextAlignmentOptions.Center;
                subText.raycastTarget = false;
                RectTransform sRect = subObj.GetComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0f, 1f);
                sRect.anchorMax = new Vector2(1f, 1f);
                sRect.pivot = new Vector2(0.5f, 1f);
                sRect.anchoredPosition = new Vector2(0f, -32f);
                sRect.sizeDelta = new Vector2(720f, 16f);

                // Clue Quote
                GameObject clueObj = new GameObject("Quote");
                clueObj.transform.SetParent(bannerObj.transform, false);
                clueText = clueObj.AddComponent<TMPro.TextMeshProUGUI>();
                clueText.fontSize = 13;
                clueText.color = Color.white;
                clueText.alignment = TMPro.TextAlignmentOptions.Center;
                clueText.raycastTarget = false;
                RectTransform cRect = clueObj.GetComponent<RectTransform>();
                cRect.anchorMin = new Vector2(0f, 0f);
                cRect.anchorMax = new Vector2(1f, 1f);
                cRect.offsetMin = new Vector2(20f, 8f);
                cRect.offsetMax = new Vector2(-20f, -48f);
            }

            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false; // Never block player clicks or gunshots

            // Populate character monologue data
            if (titleText != null)
            {
                titleText.text = $"AWAKENING MEMORY / {charData.characterName.ToUpper()}";
                titleText.color = charData.themeColor;
            }
            if (subText != null)
            {
                if (clueText != null)
                {
                    subText.text = $"{charData.characterTitle} - {charData.roleCategory}";
                }
                else
                {
                    // Fallback เมื่อมีกล่องข้อความแค่ 2 อัน (ให้แสดงทั้งฉายาและข้อความคำพูดในกล่องเดียวกัน)
                    subText.text = $"{charData.characterTitle} - {charData.roleCategory}\n<i>\"{charData.amnesiaWakingClue}\"</i>";
                }
            }
            if (clueText != null)
            {
                clueText.text = $"<i>{charData.amnesiaWakingClue}</i>";
            }

            // Smooth Fade In
            float elapsed = 0f;
            float fadeInDuration = 0.6f;
            while (elapsed < fadeInDuration)
            {
                elapsed += Time.deltaTime;
                bannerGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / fadeInDuration);
                yield return null;
            }
            bannerGroup.alpha = 1f;

            // Display for 6 seconds
            yield return new WaitForSeconds(6.0f);

            // Smooth Fade Out
            elapsed = 0f;
            float fadeOutDuration = 0.8f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.deltaTime;
                bannerGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeOutDuration);
                yield return null;
            }

            if (isInstantiated)
            {
                Destroy(bannerObj);
            }
            else
            {
                bannerObj.SetActive(false);
            }
        }
    }
}
