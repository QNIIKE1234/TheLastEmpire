using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// TutorialHUD — Non-blocking interactive tutorial tracker card & separate optional tip toast.
    /// Styled to match the game's dark purple + gold UI palette and resolves semantic UI highlight targets safely.
    /// Strictly local-player-only and never pauses Time.timeScale.
    /// </summary>
    public class TutorialHUD : MonoBehaviour
    {
        public static TutorialHUD Instance { get; private set; }

        private RectTransform _mainCard;
        private TMP_Text _headerText;
        private TMP_Text _titleText;
        private TMP_Text _hintText;
        private TMP_Text _keysText;
        private TMP_Text _progressText;
        private Image _progressFill;
        private GameObject _progressBarRoot;
        private Button _skipButton;

        private RectTransform _tipCard;
        private TMP_Text _tipTitleText;
        private TMP_Text _tipBodyText;
        private TMP_Text _tipKeysText;
        private Button _tipGotItButton;

        private RectTransform _highlightRing;
        private readonly Image[] _highlightEdges = new Image[4];
        private RectTransform _currentHighlightTarget;
        private TMP_FontAsset _font;

        public static TutorialHUD GetOrCreate()
        {
            if (Instance != null) return Instance;

            Canvas targetCanvas = FindGameplayCanvas();
            if (targetCanvas == null) return null;

            GameObject root = new GameObject("Tutorial_HUD");
            root.transform.SetParent(targetCanvas.transform, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            TutorialHUD hud = root.AddComponent<TutorialHUD>();
            hud.BuildUI();
            hud.BindManager();
            hud.RefreshUI();
            return hud;
        }

        private static Canvas FindGameplayCanvas()
        {
            GameObject gameCanvasObj = GameObject.Find("GameUI_Canvas");
            if (gameCanvasObj != null)
            {
                Canvas c = gameCanvasObj.GetComponent<Canvas>();
                if (c != null) return c;
            }

            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode != RenderMode.WorldSpace)
                {
                    return canvases[i];
                }
            }
            return null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (TutorialManager.Instance != null)
            {
                TutorialManager.Instance.OnTutorialStateChanged -= RefreshUI;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void BindManager()
        {
            if (TutorialManager.Instance != null)
            {
                TutorialManager.Instance.OnTutorialStateChanged -= RefreshUI;
                TutorialManager.Instance.OnTutorialStateChanged += RefreshUI;
            }
        }

        private void Update()
        {
            UpdateHighlightRing();
        }

        public void HideAll()
        {
            if (_mainCard != null) _mainCard.gameObject.SetActive(false);
            if (_tipCard != null) _tipCard.gameObject.SetActive(false);
            if (_highlightRing != null) _highlightRing.gameObject.SetActive(false);
            _currentHighlightTarget = null;
        }

        public void RefreshUI()
        {
            TutorialManager mgr = TutorialManager.Instance;
            if (mgr == null)
            {
                HideAll();
                return;
            }

            // 1. Main sequential step card
            TutorialStepData step = mgr.CurrentStep;
            if (mgr.IsTutorialActive && step != null)
            {
                if (_mainCard != null) _mainCard.gameObject.SetActive(true);

                if (_headerText != null)
                {
                    _headerText.text = $"TUTORIAL  {mgr.CurrentRequiredNumber} / {mgr.TotalRequiredCount}";
                }
                if (_titleText != null)
                {
                    _titleText.text = step.title ?? string.Empty;
                }
                if (_hintText != null)
                {
                    _hintText.text = !string.IsNullOrWhiteSpace(step.hintText) ? step.hintText : step.description;
                }
                if (_keysText != null)
                {
                    _keysText.text = FormatKeyBadges(step.keyBindings);
                    _keysText.gameObject.SetActive(!string.IsNullOrEmpty(_keysText.text));
                }

                if (_skipButton != null)
                {
                    _skipButton.gameObject.SetActive(mgr.AllowSkip);
                }

                UpdateProgressVisual(mgr, step);
                _currentHighlightTarget = ResolveSemanticHighlightTarget(step.highlightUiTarget);
            }
            else
            {
                if (_mainCard != null) _mainCard.gameObject.SetActive(false);
                _currentHighlightTarget = null;
            }

            // 2. Separate Optional / Contextual Tip Card
            TutorialStepData tip = mgr.ActiveOptionalStep;
            if (tip != null)
            {
                if (_tipCard != null)
                {
                    _tipCard.gameObject.SetActive(true);
                    float yPos = (_mainCard != null && _mainCard.gameObject.activeSelf) ? -490f : -255f;
                    _tipCard.anchoredPosition = new Vector2(24f, yPos);
                }
                if (_tipTitleText != null)
                {
                    _tipTitleText.text = $"TIP: {tip.title}";
                }
                if (_tipBodyText != null)
                {
                    _tipBodyText.text = !string.IsNullOrWhiteSpace(tip.description) ? tip.description : tip.hintText;
                }
                if (_tipKeysText != null)
                {
                    _tipKeysText.text = FormatKeyBadges(tip.keyBindings);
                    _tipKeysText.gameObject.SetActive(!string.IsNullOrEmpty(_tipKeysText.text));
                }
            }
            else if (_tipCard != null)
            {
                _tipCard.gameObject.SetActive(false);
            }

            if (_highlightRing != null)
            {
                _highlightRing.gameObject.SetActive(_currentHighlightTarget != null && _currentHighlightTarget.gameObject.activeInHierarchy);
            }
        }

        private void UpdateProgressVisual(TutorialManager mgr, TutorialStepData step)
        {
            if (_progressBarRoot == null || _progressText == null || _progressFill == null) return;

            if (string.Equals(step.completionEvent, "PlayerFiredAndReloaded", System.StringComparison.OrdinalIgnoreCase))
            {
                _progressBarRoot.SetActive(true);
                int done = (mgr.HasFiredInCombatStep ? 1 : 0) + (mgr.HasReloadedInCombatStep ? 1 : 0);
                _progressFill.fillAmount = done * 0.5f;
                string fireTag = mgr.HasFiredInCombatStep ? "[OK] FIRE" : "[ ] FIRE";
                string reloadTag = mgr.HasReloadedInCombatStep ? "[OK] RELOAD" : "[ ] RELOAD";
                _progressText.text = $"{fireTag}   {reloadTag}";
                return;
            }

            int target = Mathf.Max(1, step.targetCount);
            if (target > 1)
            {
                _progressBarRoot.SetActive(true);
                int cur = Mathf.Clamp(mgr.CurrentProgressInt, 0, target);
                _progressFill.fillAmount = (float)cur / target;
                _progressText.text = $"PROGRESS: {cur} / {target}";
            }
            else
            {
                _progressBarRoot.SetActive(false);
            }
        }

        private static string FormatKeyBadges(string[] keys)
        {
            if (keys == null || keys.Length == 0) return string.Empty;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < keys.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(keys[i])) continue;
                if (sb.Length > 0) sb.Append("  ");
                sb.Append('[').Append(keys[i].ToUpperInvariant()).Append(']');
            }
            return sb.ToString();
        }

        private void UpdateHighlightRing()
        {
            if (_highlightRing == null) return;

            if (_currentHighlightTarget == null || !_currentHighlightTarget.gameObject.activeInHierarchy)
            {
                if (_highlightRing.gameObject.activeSelf) _highlightRing.gameObject.SetActive(false);
                return;
            }

            if (!_highlightRing.gameObject.activeSelf) _highlightRing.gameObject.SetActive(true);

            Vector3[] corners = new Vector3[4];
            _currentHighlightTarget.GetWorldCorners(corners);
            Vector3 center = (corners[0] + corners[2]) * 0.5f;
            float w = Vector3.Distance(corners[0], corners[3]);
            float h = Vector3.Distance(corners[0], corners[1]);

            Canvas parentCanvas = GetComponentInParent<Canvas>();
            float scaleFactor = (parentCanvas != null && parentCanvas.scaleFactor > 0.01f) ? parentCanvas.scaleFactor : 1f;
            float logicalW = w / scaleFactor;
            float logicalH = h / scaleFactor;

            // Never highlight fullscreen/oversized container panels (only small HUD widgets/buttons)
            if (logicalW < 10f || logicalH < 10f || logicalW > 650f || logicalH > 420f)
            {
                if (_highlightRing.gameObject.activeSelf) _highlightRing.gameObject.SetActive(false);
                return;
            }

            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5.5f) * 0.06f;

            _highlightRing.position = center;
            _highlightRing.sizeDelta = new Vector2(logicalW + 14f, logicalH + 14f) * pulse;

            float alpha = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f));
            Color edgeCol = new Color(1f, 0.86f, 0.22f, alpha);
            for (int i = 0; i < _highlightEdges.Length; i++)
            {
                if (_highlightEdges[i] != null) _highlightEdges[i].color = edgeCol;
            }
        }

        private static RectTransform ResolveSemanticHighlightTarget(string semanticKey)
        {
            if (string.IsNullOrWhiteSpace(semanticKey)) return null;

            switch (semanticKey.Trim().ToLowerInvariant())
            {
                case "inventory_btn":
                    return FindButtonRectInMenuHud("inv", "bag", "backpack");
                case "craft_btn":
                    return FindButtonRectInMenuHud("craft", "build", "wrench");
                case "upgrade_btn":
                    return FindButtonRectInMenuHud("upgrade", "artifact");
                case "minimap":
                    {
                        GameObject mm = GameObject.Find("MIniMap_HUD") ?? GameObject.Find("Minimap");
                        return mm != null ? mm.GetComponent<RectTransform>() : null;
                    }
                case "shift_ability":
                    return FindNamedRect("ShiftAbility", "ShiftIcon", "Shift_HUD");
                case "ammo":
                    return FindNamedRect("Ammo", "WeaponHUD", "AmmoText");
                case "shop_hud":
                    return null; // Shop_HUD is a fullscreen container; never highlight it before opening
                case "weather":
                    return FindNamedRect("WeatherHUD", "Weather_HUD");
                case "party_hud":
                    return FindNamedRect("PartyStatusHUD", "PartyHUD");
                default:
                    return FindNamedRect(semanticKey);
            }
        }

        private static RectTransform FindButtonRectInMenuHud(params string[] keywords)
        {
            GameObject menuHud = GameObject.Find("Menu_HUD");
            if (menuHud == null) return null;

            Button[] buttons = menuHud.GetComponentsInChildren<Button>(false);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                string lower = buttons[i].gameObject.name.ToLowerInvariant();
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (lower.Contains(keywords[k]))
                    {
                        return buttons[i].GetComponent<RectTransform>();
                    }
                }
            }
            return null;
        }

        private static RectTransform FindNamedRect(params string[] nameHints)
        {
            GameObject canvas = GameObject.Find("GameUI_Canvas");
            if (canvas == null) return null;

            RectTransform[] rects = canvas.GetComponentsInChildren<RectTransform>(false);
            for (int i = 0; i < rects.Length; i++)
            {
                RectTransform r = rects[i];
                if (r == null) continue;
                string lower = r.gameObject.name.ToLowerInvariant();
                for (int h = 0; h < nameHints.Length; h++)
                {
                    if (lower.Contains(nameHints[h].ToLowerInvariant()))
                    {
                        return r;
                    }
                }
            }
            return null;
        }

        private void HandleSkipClicked()
        {
            bool shown = NotificationHUD.ShowConfirm(
                "SKIP TUTORIAL",
                "SKIP THE TUTORIAL?\nYOU CAN REPLAY IT LATER FROM SETTINGS.",
                onYes: () => TutorialManager.MarkSkipped(),
                onNo: null,
                yesLabel: "SKIP",
                noLabel: "CONTINUE");

            if (!shown)
            {
                TutorialManager.MarkSkipped();
            }
        }

        private void HandleTipGotItClicked()
        {
            TutorialManager.Instance?.AcknowledgeActiveOptionalStep();
        }

        // =========================================================================
        //  UI Construction (Matches Dark Purple + Cream/Gold Game Palette)
        // =========================================================================

        private void BuildUI()
        {
            _font = ResolveSharedFont();

            Color cardBg = new Color(0.16f, 0.08f, 0.22f, 0.92f);
            Color borderCol = new Color(0.96f, 0.82f, 0.32f, 0.95f);
            Color accentGold = new Color(1.0f, 0.84f, 0.28f, 1f);
            Color skipBg = new Color(0.48f, 0.14f, 0.20f, 0.95f);

            // 1. Main Tutorial Card (Top-Left below Minimap/HP bars — zero HUD overlap)
            _mainCard = CreateBorderedCard(transform, "TutorialMainCard", new Vector2(24f, -255f), new Vector2(420f, 215f), cardBg, borderCol);

            _headerText = CreateLabel(_mainCard, "HeaderText", "TUTORIAL  1 / 10", 20f, FontStyles.Bold, accentGold, TextAlignmentOptions.Left);
            SetRect(_headerText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-106f, -10f));

            _skipButton = CreateCompactButton(_mainCard, "SkipButton", "SKIP", skipBg, Color.white, 17f, HandleSkipClicked);
            RectTransform skipRt = _skipButton.GetComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1f, 1f);
            skipRt.anchorMax = new Vector2(1f, 1f);
            skipRt.pivot = new Vector2(1f, 1f);
            skipRt.anchoredPosition = new Vector2(-12f, -10f);
            skipRt.sizeDelta = new Vector2(82f, 30f);

            _titleText = CreateLabel(_mainCard, "TitleText", "MOVE AND AIM", 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            SetRect(_titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -74f), new Vector2(-16f, -40f));

            _hintText = CreateLabel(_mainCard, "HintText", "Move around with [W A S D]", 19f, FontStyles.Normal, new Color(0.92f, 0.90f, 0.96f, 1f), TextAlignmentOptions.TopLeft);
            _hintText.textWrappingMode = TextWrappingModes.Normal;
            SetRect(_hintText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -134f), new Vector2(-16f, -76f));

            _keysText = CreateLabel(_mainCard, "KeysText", "[W]  [A]  [S]  [D]", 18f, FontStyles.Bold, accentGold, TextAlignmentOptions.Left);
            SetRect(_keysText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 46f), new Vector2(-16f, 74f));

            // Progress bar area at bottom of Main Card
            GameObject progGo = new GameObject("ProgressBarRoot");
            progGo.transform.SetParent(_mainCard, false);
            RectTransform progRt = progGo.AddComponent<RectTransform>();
            SetRect(progRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 12f), new Vector2(-16f, 42f));
            _progressBarRoot = progGo;

            GameObject barBg = new GameObject("BarBG");
            barBg.transform.SetParent(progRt, false);
            Image bgImg = barBg.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.04f, 0.12f, 0.95f);
            SetRect(barBg.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 10f));

            GameObject barFill = new GameObject("BarFill");
            barFill.transform.SetParent(barBg.transform, false);
            _progressFill = barFill.AddComponent<Image>();
            _progressFill.color = accentGold;
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillAmount = 0f;
            SetRect(barFill.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _progressText = CreateLabel(progRt, "ProgressText", "PROGRESS: 0 / 6", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            SetRect(_progressText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 12f), new Vector2(0f, 2f));

            // 2. Separate Optional / Contextual Tip Card
            Color tipBg = new Color(0.11f, 0.14f, 0.24f, 0.92f);
            Color tipBorder = new Color(0.35f, 0.80f, 1.0f, 0.95f);
            _tipCard = CreateBorderedCard(transform, "TutorialOptionalTipCard", new Vector2(24f, -490f), new Vector2(420f, 165f), tipBg, tipBorder);

            _tipTitleText = CreateLabel(_tipCard, "TipTitle", "TIP: BUILDING SHELTER", 21f, FontStyles.Bold, tipBorder, TextAlignmentOptions.Left);
            SetRect(_tipTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -38f), new Vector2(-106f, -10f));

            _tipGotItButton = CreateCompactButton(_tipCard, "GotItButton", "GOT IT", new Color(0.18f, 0.45f, 0.62f, 0.95f), Color.white, 16f, HandleTipGotItClicked);
            RectTransform gotRt = _tipGotItButton.GetComponent<RectTransform>();
            gotRt.anchorMin = new Vector2(1f, 1f);
            gotRt.anchorMax = new Vector2(1f, 1f);
            gotRt.pivot = new Vector2(1f, 1f);
            gotRt.anchoredPosition = new Vector2(-12f, -10f);
            gotRt.sizeDelta = new Vector2(86f, 28f);

            _tipBodyText = CreateLabel(_tipCard, "TipBody", "", 17f, FontStyles.Normal, new Color(0.92f, 0.95f, 1f, 1f), TextAlignmentOptions.TopLeft);
            _tipBodyText.textWrappingMode = TextWrappingModes.Normal;
            SetRect(_tipBodyText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(14f, 34f), new Vector2(-14f, -42f));

            _tipKeysText = CreateLabel(_tipCard, "TipKeys", "", 16f, FontStyles.Bold, accentGold, TextAlignmentOptions.Left);
            SetRect(_tipKeysText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 8f), new Vector2(-14f, 32f));

            // 3. Non-blocking hollow 4-edge pulsing UI highlight frame (zero solid center fill!)
            GameObject ringGo = new GameObject("TutorialHighlightRing");
            ringGo.transform.SetParent(transform, false);
            _highlightRing = ringGo.AddComponent<RectTransform>();
            const float thickness = 4f;
            _highlightEdges[0] = CreateHighlightEdge(_highlightRing, "EdgeTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
            _highlightEdges[1] = CreateHighlightEdge(_highlightRing, "EdgeBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
            _highlightEdges[2] = CreateHighlightEdge(_highlightRing, "EdgeLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f));
            _highlightEdges[3] = CreateHighlightEdge(_highlightRing, "EdgeRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero);
            ringGo.SetActive(false);
        }

        private static Image CreateHighlightEdge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject edge = new GameObject(name);
            edge.transform.SetParent(parent, false);
            RectTransform rt = edge.AddComponent<RectTransform>();
            SetRect(rt, anchorMin, anchorMax, offsetMin, offsetMax);
            Image img = edge.AddComponent<Image>();
            img.color = new Color(1f, 0.86f, 0.22f, 0.9f);
            img.raycastTarget = false;
            return img;
        }

        private TMP_FontAsset ResolveSharedFont()
        {
            TMP_Text[] sceneTexts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sceneTexts.Length; i++)
            {
                if (sceneTexts[i] != null && sceneTexts[i].font != null)
                {
                    return sceneTexts[i].font;
                }
            }
            return TMP_Settings.defaultFontAsset;
        }

        private static RectTransform CreateBorderedCard(Transform parent, string name, Vector2 topLeftPos, Vector2 size, Color bgColor, Color borderColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = false;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(3f, -3f);

            return rt;
        }

        private TMP_Text CreateLabel(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Button CreateCompactButton(Transform parent, string name, string label, Color bgColor, Color textColor, float fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bgColor;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.94f, 0.78f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            TMP_Text txt = CreateLabel(go.transform, "Label", label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            return btn;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
