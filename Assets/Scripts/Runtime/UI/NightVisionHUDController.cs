using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// Controls the scene NightVision_HUD panel for wearable night optics and flashlight:
    /// - Night Vision Goggles (100/100 energy, drains 1 unit every 4s)
    /// - Thermal Bio-Visor    (100/100 energy, drains 1 unit every 4s)
    /// - Tactical Flashlight  (100/100 energy, drains 1% every 6s)
    /// Auto-binds to Panel, Icon, Title, Amount, TimeSlider, Fill, and Button (OFF/ON toggle).
    /// </summary>
    public class NightVisionHUDController : MonoBehaviour
    {
        public static NightVisionHUDController Instance { get; private set; }

        [Header("UI References (Auto-discovered under NightVision_HUD)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private Slider timeSlider;
        [SerializeField] private Image sliderFillImage;
        [SerializeField] private Button toggleButton;
        [SerializeField] private TMP_Text toggleButtonText;
        [SerializeField] private Button hideHudButton;

        [Header("Hide / Slide Animation")]
        [Tooltip("Horizontal slide offset on Panel when hidden off the right edge (+420 slides 400px panel + 20px margin cleanly off-screen)")]
        [SerializeField] private float hiddenSlideOffsetX = 420f;
        [SerializeField] private float hiddenButtonRotationZ = 90f;
        [SerializeField] private float shownButtonRotationZ = 270f;
        [SerializeField] private float slideLerpSpeed = 16f;

        private RectTransform _panelRect;
        private Vector2 _shownPanelAnchoredPos;
        private bool _hasCapturedShownPos = false;
        private bool _isCollapsed = false;

        private NightCombatItemManager.NightGearType _lastRenderedGear = NightCombatItemManager.NightGearType.None;
        private int _lastDisplayedEnergy = -1;
        private bool _lastPoweredOn = false;
        private bool _isBound = false;

        private static readonly Color ColorNvg = new Color(0.24f, 0.92f, 0.42f, 1f);
        private static readonly Color ColorThermal = new Color(1.00f, 0.54f, 0.16f, 1f);
        private static readonly Color ColorFlashlight = new Color(1.00f, 0.88f, 0.35f, 1f);
        private static readonly Color ColorLowEnergy = new Color(0.96f, 0.24f, 0.22f, 1f);
        private static readonly Color ColorPaused = new Color(0.50f, 0.54f, 0.58f, 1f);

        private void Awake()
        {
            if (Instance == null || Instance == this)
            {
                Instance = this;
            }
            BindUIReferences();
            HidePanelImmediate();
        }

        private void OnDestroy()
        {
            if (toggleButton != null)
            {
                toggleButton.onClick.RemoveListener(HandleToggleButtonClicked);
            }
            if (hideHudButton != null)
            {
                hideHudButton.onClick.RemoveListener(HandleHideHudButtonClicked);
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void BindUIReferences()
        {
            if (_isBound && panelRoot != null) return;

            Transform panelT = panelRoot != null ? panelRoot.transform : transform.Find("Panel");
            if (panelT == null) return;
            panelRoot = panelT.gameObject;
            _panelRect = panelT as RectTransform;
            if (_panelRect != null && !_hasCapturedShownPos)
            {
                _shownPanelAnchoredPos = _panelRect.anchoredPosition;
                _hasCapturedShownPos = true;
            }

            if (iconImage == null)
            {
                Transform t = panelT.Find("Icon");
                if (t != null) iconImage = t.GetComponent<Image>();
            }

            if (titleText == null)
            {
                Transform t = panelT.Find("Title");
                if (t != null) titleText = t.GetComponent<TMP_Text>();
            }

            if (amountText == null)
            {
                Transform t = panelT.Find("Amount");
                if (t != null) amountText = t.GetComponent<TMP_Text>();
            }

            if (timeSlider == null)
            {
                Transform t = panelT.Find("TimeSlider");
                if (t != null) timeSlider = t.GetComponent<Slider>();
            }

            if (timeSlider != null)
            {
                timeSlider.interactable = false;
                timeSlider.minValue = 0f;
                timeSlider.maxValue = NightCombatItemManager.MaxGearEnergy;
                timeSlider.wholeNumbers = false;

                if (sliderFillImage == null)
                {
                    if (timeSlider.fillRect != null)
                    {
                        sliderFillImage = timeSlider.fillRect.GetComponent<Image>();
                    }
                    if (sliderFillImage == null)
                    {
                        Transform fillT = timeSlider.transform.Find("Fill Area/Fill");
                        if (fillT != null) sliderFillImage = fillT.GetComponent<Image>();
                    }
                }
            }

            if (toggleButton == null)
            {
                Transform t = panelT.Find("Button");
                if (t != null) toggleButton = t.GetComponent<Button>();
            }

            if (toggleButton != null)
            {
                toggleButton.onClick.RemoveListener(HandleToggleButtonClicked);
                toggleButton.onClick.AddListener(HandleToggleButtonClicked);
                if (toggleButtonText == null)
                {
                    toggleButtonText = toggleButton.GetComponentInChildren<TMP_Text>(true);
                }
            }

            if (hideHudButton == null)
            {
                Transform t = panelT.Find("HideHudButton");
                if (t != null) hideHudButton = t.GetComponent<Button>();
            }

            if (hideHudButton != null)
            {
                hideHudButton.onClick.RemoveListener(HandleHideHudButtonClicked);
                hideHudButton.onClick.AddListener(HandleHideHudButtonClicked);
                ApplyHideButtonRotation();
            }

            _isBound = true;
        }

        public void HidePanelImmediate()
        {
            _isCollapsed = false;
            if (_panelRect != null && _hasCapturedShownPos)
            {
                _panelRect.anchoredPosition = _shownPanelAnchoredPos;
            }
            ApplyHideButtonRotation();

            if (panelRoot != null && panelRoot.activeSelf)
            {
                panelRoot.SetActive(false);
            }
            _lastRenderedGear = NightCombatItemManager.NightGearType.None;
            _lastDisplayedEnergy = -1;
            _lastPoweredOn = false;
        }

        private void HandleHideHudButtonClicked()
        {
            SetCollapsed(!_isCollapsed, immediate: false);
        }

        public void SetCollapsed(bool collapsed, bool immediate = false)
        {
            _isCollapsed = collapsed;
            ApplyHideButtonRotation();

            if (immediate && _panelRect != null && _hasCapturedShownPos)
            {
                _panelRect.anchoredPosition = GetTargetPanelAnchoredPos();
            }
        }

        private Vector2 GetTargetPanelAnchoredPos()
        {
            return _isCollapsed
                ? new Vector2(_shownPanelAnchoredPos.x + hiddenSlideOffsetX, _shownPanelAnchoredPos.y)
                : _shownPanelAnchoredPos;
        }

        private void ApplyHideButtonRotation()
        {
            if (hideHudButton == null) return;
            RectTransform btnRect = hideHudButton.transform as RectTransform;
            if (btnRect == null) return;

            Vector3 euler = btnRect.localEulerAngles;
            euler.z = _isCollapsed ? hiddenButtonRotationZ : shownButtonRotationZ;
            btnRect.localEulerAngles = euler;
        }

        private void UpdateSlideAnimation()
        {
            if (_panelRect == null || !_hasCapturedShownPos || panelRoot == null || !panelRoot.activeSelf) return;

            Vector2 target = GetTargetPanelAnchoredPos();
            Vector2 current = _panelRect.anchoredPosition;
            if ((target - current).sqrMagnitude <= 0.04f)
            {
                _panelRect.anchoredPosition = target;
                return;
            }

            float t = 1f - Mathf.Exp(-slideLerpSpeed * Time.unscaledDeltaTime);
            _panelRect.anchoredPosition = Vector2.Lerp(current, target, t);
        }

        private void HandleToggleButtonClicked()
        {
            if (NightCombatItemManager.Instance == null) return;
            NightCombatItemManager.Instance.ToggleDisplayedGearPower();
            RefreshDisplay();
        }

        private void Update()
        {
            RefreshDisplay();
            UpdateSlideAnimation();
        }

        public void RefreshDisplay()
        {
            if (!_isBound || panelRoot == null)
            {
                BindUIReferences();
                if (panelRoot == null) return;
            }

            NightCombatItemManager mgr = NightCombatItemManager.Instance;
            if (mgr == null)
            {
                HidePanelImmediate();
                return;
            }

            NightCombatItemManager.NightGearType gear = mgr.DisplayedGearType;
            float energy = mgr.GetGearEnergy(gear);
            if (gear == NightCombatItemManager.NightGearType.None || !mgr.IsGearEquipped(gear) || energy <= 0.001f)
            {
                HidePanelImmediate();
                return;
            }

            if (!panelRoot.activeSelf)
            {
                panelRoot.SetActive(true);
            }

            bool isPowerOn = mgr.IsGearPoweredOn(gear);
            int displayEnergy = Mathf.Clamp(Mathf.CeilToInt(energy), 0, Mathf.RoundToInt(NightCombatItemManager.MaxGearEnergy));
            bool gearChanged = gear != _lastRenderedGear;

            // Update static device identity (icon + title) when device type changes
            if (gearChanged)
            {
                _lastRenderedGear = gear;
                if (_isCollapsed)
                {
                    SetCollapsed(false, immediate: false);
                }
                string itemName = NightCombatItemManager.GetItemNameForGear(gear);

                if (titleText != null)
                {
                    titleText.text = GetShortDisplayTitle(gear);
                }

                if (iconImage != null && ItemDatabase.Instance != null && !string.IsNullOrEmpty(itemName))
                {
                    ItemData data = ItemDatabase.Instance.GetItemByName(itemName);
                    if (data != null && data.icon != null)
                    {
                        iconImage.sprite = data.icon;
                        iconImage.preserveAspect = true;
                    }
                }
            }

            // Update smooth slider value every frame
            if (timeSlider != null)
            {
                timeSlider.value = Mathf.Clamp(energy, 0f, NightCombatItemManager.MaxGearEnergy);
            }

            // Update color based on gear type, power state, and low battery warning
            if (sliderFillImage != null)
            {
                Color baseColor = GetGearAccentColor(gear);
                if (!isPowerOn)
                {
                    sliderFillImage.color = Color.Lerp(baseColor, ColorPaused, 0.65f);
                }
                else if (displayEnergy <= 20)
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                    sliderFillImage.color = Color.Lerp(baseColor, ColorLowEnergy, pulse);
                }
                else
                {
                    sliderFillImage.color = baseColor;
                }
            }

            if (iconImage != null)
            {
                iconImage.color = isPowerOn ? Color.white : new Color(0.60f, 0.60f, 0.60f, 0.85f);
            }

            // Update numeric energy text only when integer value changes (zero string GC per frame)
            if (displayEnergy != _lastDisplayedEnergy)
            {
                _lastDisplayedEnergy = displayEnergy;
                if (amountText != null)
                {
                    amountText.text = $"{displayEnergy}/100";
                }
            }

            // Update toggle button label: "OFF" when active (click to turn off), "ON" when paused (click to resume)
            if (isPowerOn != _lastPoweredOn || gearChanged)
            {
                _lastPoweredOn = isPowerOn;
                if (toggleButtonText != null)
                {
                    toggleButtonText.text = isPowerOn ? "OFF" : "ON";
                }
            }
        }

        private static string GetShortDisplayTitle(NightCombatItemManager.NightGearType gear)
        {
            switch (gear)
            {
                case NightCombatItemManager.NightGearType.NightVisionGoggles:
                    return "Night Vision";
                case NightCombatItemManager.NightGearType.ThermalBioVisor:
                    return "Thermal Visor";
                case NightCombatItemManager.NightGearType.TacticalFlashlight:
                    return "Flashlight";
                default:
                    return "Night Vision";
            }
        }

        private static Color GetGearAccentColor(NightCombatItemManager.NightGearType gear)
        {
            switch (gear)
            {
                case NightCombatItemManager.NightGearType.NightVisionGoggles:
                    return ColorNvg;
                case NightCombatItemManager.NightGearType.ThermalBioVisor:
                    return ColorThermal;
                case NightCombatItemManager.NightGearType.TacticalFlashlight:
                    return ColorFlashlight;
                default:
                    return ColorNvg;
            }
        }
    }
}
