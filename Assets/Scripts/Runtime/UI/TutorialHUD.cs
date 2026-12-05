  using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// TutorialHUD — Non-blocking interactive tutorial tracker card & separate optional tip toast.
    /// Supports both an authored Prefab/Scene instance (Tutorial_HUD.prefab with Inspector SerializeFields)
    /// and a procedural fallback if no prefab is present.
    /// Strictly local-player-only and never pauses Time.timeScale.
    /// </summary>
    public class TutorialHUD : MonoBehaviour
    {
        public static TutorialHUD Instance { get; private set; }

        private const string AddressablePrefabKey = "Prefabs/UI/Tutorial_HUD";

        [Header("Main Tutorial Card References")]
        [SerializeField] private RectTransform mainCard;
        [SerializeField] private TMP_Text headerText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private TMP_Text keysText;
        [SerializeField] private GameObject progressBarRoot;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private Button skipButton;

        [Header("Optional Tip Card References")]
        [SerializeField] private RectTransform tipCard;
        [SerializeField] private TMP_Text tipTitleText;
        [SerializeField] private TMP_Text tipBodyText;
        [SerializeField] private TMP_Text tipKeysText;
        [SerializeField] private Button tipGotItButton;

        [Header("Highlight Frame (Optional — Auto-loads UI_Hitbox_Sprites_5)")]
        [SerializeField] private Sprite highlightFrameSprite;
        [SerializeField] private float highlightPixelsPerUnitMultiplier = 3f;

        private RectTransform _highlightRing;
        private Image _highlightSpriteImage;
        private readonly Image[] _highlightEdges = new Image[4];
        private RectTransform _currentHighlightTarget;
        private TMP_FontAsset _font;
        private bool _usesAuthoredLayout = false;
        private bool _isInitialized = false;

        public static TutorialHUD GetOrCreate()
        {
            if (Instance != null)
            {
                Instance.EnsureInitialized();
                return Instance;
            }

            // 1. Prefer an existing authored TutorialHUD placed in the scene (e.g. under GameUI_Canvas)
            TutorialHUD existing = FindFirstObjectByType<TutorialHUD>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                existing.gameObject.SetActive(true);
                existing.EnsureInitialized();
                existing.RefreshUI();
                return existing;
            }

            Canvas targetCanvas = FindGameplayCanvas();
            if (targetCanvas == null) return null;

            // 2. Try loading the authored Tutorial_HUD prefab via Addressables or Resources
            GameObject prefab = AddressableManager.LoadAsset<GameObject>(AddressablePrefabKey)
                             ?? AddressableManager.LoadAsset<GameObject>("Tutorial_HUD")
                             ?? Resources.Load<GameObject>("Prefabs/UI/Tutorial_HUD");

            if (prefab != null)
            {
                GameObject spawned = Instantiate(prefab, targetCanvas.transform, false);
                spawned.name = "Tutorial_HUD";
                TutorialHUD prefabHud = spawned.GetComponent<TutorialHUD>();
                if (prefabHud == null)
                {
                    prefabHud = spawned.AddComponent<TutorialHUD>();
                }
                Instance = prefabHud;
                prefabHud.EnsureInitialized();
                prefabHud.RefreshUI();
                return prefabHud;
            }

            // 3. Procedural fallback if no prefab or scene instance exists
            GameObject root = new GameObject("Tutorial_HUD");
            root.transform.SetParent(targetCanvas.transform, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            TutorialHUD hud = root.AddComponent<TutorialHUD>();
            hud.BuildFallbackUI();
            hud.EnsureInitialized();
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
            EnsureInitialized();
        }

        private void Start()
        {
            EnsureInitialized();
            RefreshUI();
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

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                BindManager();
                return;
            }

            AutoWireReferences();
            if (mainCard != null)
            {
                _usesAuthoredLayout = true;
            }
            EnsureHighlightRing();
            WireButtons();
            BindManager();
            _isInitialized = true;
        }

        public void AutoWireReferences()
        {
            if (mainCard == null)
            {
                Transform mc = transform.Find("MainCard") ?? transform.Find("TutorialMainCard");
                if (mc != null) mainCard = mc.GetComponent<RectTransform>();
            }

            if (mainCard != null)
            {
                if (headerText == null) headerText = FindChildTMP(mainCard, "Header_Text", "HeaderText");
                if (titleText == null) titleText = FindChildTMP(mainCard, "Title_Text", "TitleText");
                if (hintText == null) hintText = FindChildTMP(mainCard, "Hint_Text", "HintText");
                if (keysText == null) keysText = FindChildTMP(mainCard, "Keys_Text", "KeysText");
                if (skipButton == null) skipButton = FindChildButton(mainCard, "Skip_Button", "SkipButton");

                if (progressBarRoot == null)
                {
                    Transform pb = mainCard.Find("ProgressBar") ?? mainCard.Find("ProgressBarRoot");
                    if (pb != null) progressBarRoot = pb.gameObject;
                }
                if (progressBarRoot != null)
                {
                    if (progressText == null) progressText = FindChildTMP(progressBarRoot.transform, "Progress_Text", "ProgressText");
                    if (progressFill == null)
                    {
                        Transform pf = progressBarRoot.transform.Find("Progress_Fill")
                                    ?? progressBarRoot.transform.Find("BarBG/BarFill")
                                    ?? progressBarRoot.transform.Find("BarFill");
                        if (pf != null) progressFill = pf.GetComponent<Image>();
                    }
                }
            }

            if (tipCard == null)
            {
                Transform tc = transform.Find("TipCard") ?? transform.Find("TutorialOptionalTipCard");
                if (tc != null) tipCard = tc.GetComponent<RectTransform>();
            }

            if (tipCard != null)
            {
                if (tipTitleText == null) tipTitleText = FindChildTMP(tipCard, "TipTitle_Text", "TipTitle");
                if (tipBodyText == null) tipBodyText = FindChildTMP(tipCard, "TipBody_Text", "TipBody");
                if (tipKeysText == null) tipKeysText = FindChildTMP(tipCard, "TipKeys_Text", "TipKeys");
                if (tipGotItButton == null) tipGotItButton = FindChildButton(tipCard, "GotIt_Button", "GotItButton");
            }
        }

        private static TMP_Text FindChildTMP(Transform parent, params string[] names)
        {
            if (parent == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                Transform t = parent.Find(names[i]);
                if (t != null)
                {
                    TMP_Text tmp = t.GetComponent<TMP_Text>();
                    if (tmp != null) return tmp;
                }
            }
            TMP_Text[] all = parent.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                for (int n = 0; n < names.Length; n++)
                {
                    if (all[i].gameObject.name.Equals(names[n], System.StringComparison.OrdinalIgnoreCase))
                    {
                        return all[i];
                    }
                }
            }
            return null;
        }

        private static Button FindChildButton(Transform parent, params string[] names)
        {
            if (parent == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                Transform t = parent.Find(names[i]);
                if (t != null)
                {
                    Button btn = t.GetComponent<Button>();
                    if (btn != null) return btn;
                }
            }
            Button[] all = parent.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                for (int n = 0; n < names.Length; n++)
                {
                    if (all[i].gameObject.name.Equals(names[n], System.StringComparison.OrdinalIgnoreCase))
                    {
                        return all[i];
                    }
                }
            }
            return null;
        }

        private void WireButtons()
        {
            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(HandleSkipClicked);
                skipButton.onClick.AddListener(HandleSkipClicked);
            }
            if (tipGotItButton != null)
            {
                tipGotItButton.onClick.RemoveListener(HandleTipGotItClicked);
                tipGotItButton.onClick.AddListener(HandleTipGotItClicked);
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
            if (mainCard != null) mainCard.gameObject.SetActive(false);
            if (tipCard != null) tipCard.gameObject.SetActive(false);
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
                if (mainCard != null) mainCard.gameObject.SetActive(true);

                if (headerText != null)
                {
                    headerText.text = $"TUTORIAL  {mgr.CurrentRequiredNumber} / {mgr.TotalRequiredCount}";
                }
                if (titleText != null)
                {
                    titleText.text = step.title ?? string.Empty;
                }
                if (hintText != null)
                {
                    hintText.text = !string.IsNullOrWhiteSpace(step.hintText) ? step.hintText : step.description;
                }
                if (keysText != null)
                {
                    keysText.text = FormatKeyBadges(step.keyBindings);
                    keysText.gameObject.SetActive(!string.IsNullOrEmpty(keysText.text));
                }

                if (skipButton != null)
                {
                    skipButton.gameObject.SetActive(mgr.AllowSkip);
                }

                UpdateProgressVisual(mgr, step);
                if (!string.Equals(_resolvedHighlightKey, step.highlightUiTarget, System.StringComparison.Ordinal) ||
                    (_currentHighlightTarget == null && !string.IsNullOrWhiteSpace(step.highlightUiTarget)))
                {
                    _resolvedHighlightKey = step.highlightUiTarget;
                    _currentHighlightTarget = ResolveSemanticHighlightTarget(step.highlightUiTarget);
                }
            }
            else
            {
                if (mainCard != null) mainCard.gameObject.SetActive(false);
                _currentHighlightTarget = null;
                _resolvedHighlightKey = null;
            }

            // 2. Separate Optional / Contextual Tip Card
            TutorialStepData tip = mgr.ActiveOptionalStep;
            if (tip != null)
            {
                if (tipCard != null)
                {
                    tipCard.gameObject.SetActive(true);
                    if (!_usesAuthoredLayout)
                    {
                        float yPos = (mainCard != null && mainCard.gameObject.activeSelf) ? -495f : -255f;
                        tipCard.anchoredPosition = new Vector2(24f, yPos);
                    }
                }
                if (tipTitleText != null)
                {
                    tipTitleText.text = $"TIP: {tip.title}";
                }
                if (tipBodyText != null)
                {
                    tipBodyText.text = !string.IsNullOrWhiteSpace(tip.description) ? tip.description : tip.hintText;
                }
                if (tipKeysText != null)
                {
                    tipKeysText.text = FormatKeyBadges(tip.keyBindings);
                    tipKeysText.gameObject.SetActive(!string.IsNullOrEmpty(tipKeysText.text));
                }
            }
            else if (tipCard != null)
            {
                tipCard.gameObject.SetActive(false);
            }

            if (_highlightRing != null)
            {
                _highlightRing.gameObject.SetActive(_currentHighlightTarget != null && _currentHighlightTarget.gameObject.activeInHierarchy);
            }
        }

        private void UpdateProgressVisual(TutorialManager mgr, TutorialStepData step)
        {
            if (progressBarRoot == null) return;

            if (string.Equals(step.completionEvent, "PlayerFiredAndReloaded", System.StringComparison.OrdinalIgnoreCase))
            {
                progressBarRoot.SetActive(true);
                int done = (mgr.HasFiredInCombatStep ? 1 : 0) + (mgr.HasReloadedInCombatStep ? 1 : 0);
                if (progressFill != null) progressFill.fillAmount = done * 0.5f;
                if (progressText != null)
                {
                    string fireTag = mgr.HasFiredInCombatStep ? "[OK] FIRE" : "[ ] FIRE";
                    string reloadTag = mgr.HasReloadedInCombatStep ? "[OK] RELOAD" : "[ ] RELOAD";
                    progressText.text = $"{fireTag}   {reloadTag}";
                }
                return;
            }

            int target = Mathf.Max(1, step.targetCount);
            if (target > 1)
            {
                progressBarRoot.SetActive(true);
                int cur = Mathf.Clamp(mgr.CurrentProgressInt, 0, target);
                if (progressFill != null) progressFill.fillAmount = (float)cur / target;
                if (progressText != null) progressText.text = $"PROGRESS: {cur} / {target}";
            }
            else
            {
                progressBarRoot.SetActive(false);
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

        private void EnsureHighlightRing()
        {
            if (_highlightRing != null) return;

            if (highlightFrameSprite == null)
            {
                highlightFrameSprite = ResolveDefaultHighlightSprite();
            }

            GameObject ringGo = new GameObject("TutorialHighlightRing");
            ringGo.transform.SetParent(transform, false);
            _highlightRing = ringGo.AddComponent<RectTransform>();

            if (highlightFrameSprite != null)
            {
                _highlightSpriteImage = ringGo.AddComponent<Image>();
                _highlightSpriteImage.sprite = highlightFrameSprite;
                _highlightSpriteImage.type = highlightFrameSprite.border.sqrMagnitude > 0.01f
                    ? Image.Type.Sliced
                    : Image.Type.Simple;
                _highlightSpriteImage.pixelsPerUnitMultiplier = Mathf.Max(0.01f, highlightPixelsPerUnitMultiplier);
                _highlightSpriteImage.preserveAspect = false;
                _highlightSpriteImage.color = Color.white;
                _highlightSpriteImage.raycastTarget = false;
            }
            else
            {
                const float thickness = 4f;
                _highlightEdges[0] = CreateHighlightEdge(_highlightRing, "EdgeTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
                _highlightEdges[1] = CreateHighlightEdge(_highlightRing, "EdgeBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
                _highlightEdges[2] = CreateHighlightEdge(_highlightRing, "EdgeLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f));
                _highlightEdges[3] = CreateHighlightEdge(_highlightRing, "EdgeRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero);
            }

            ringGo.SetActive(false);
        }

        private static Sprite ResolveDefaultHighlightSprite()
        {
            Sprite direct = AddressableManager.LoadAsset<Sprite>("Image/UI/UI_Hitbox_Sprites[UI_Hitbox_Sprites_5]");
            if (direct != null) return direct;

            Sprite[] sheet = AddressableManager.LoadAllSprites("Image/UI/UI_Hitbox_Sprites");
            if (sheet != null)
            {
                for (int i = 0; i < sheet.Length; i++)
                {
                    if (sheet[i] != null && sheet[i].name.Equals("UI_Hitbox_Sprites_5", System.StringComparison.OrdinalIgnoreCase))
                    {
                        return sheet[i];
                    }
                }
            }

            Sprite[] allLoaded = Resources.FindObjectsOfTypeAll<Sprite>();
            for (int i = 0; i < allLoaded.Length; i++)
            {
                if (allLoaded[i] != null && allLoaded[i].name.Equals("UI_Hitbox_Sprites_5", System.StringComparison.OrdinalIgnoreCase))
                {
                    return allLoaded[i];
                }
            }
            return null;
        }

        private readonly Vector3[] _highlightCornersBuffer = new Vector3[4];
        private Canvas _cachedParentCanvas;
        private string _resolvedHighlightKey;

        private void UpdateHighlightRing()
        {
            if (_highlightRing == null) return;

            if (_currentHighlightTarget == null || !_currentHighlightTarget.gameObject.activeInHierarchy)
            {
                if (_highlightRing.gameObject.activeSelf) _highlightRing.gameObject.SetActive(false);
                return;
            }

            if (!_highlightRing.gameObject.activeSelf) _highlightRing.gameObject.SetActive(true);

            _currentHighlightTarget.GetWorldCorners(_highlightCornersBuffer);
            Vector3 center = (_highlightCornersBuffer[0] + _highlightCornersBuffer[2]) * 0.5f;
            float w = Vector3.Distance(_highlightCornersBuffer[0], _highlightCornersBuffer[3]);
            float h = Vector3.Distance(_highlightCornersBuffer[0], _highlightCornersBuffer[1]);

            if (_cachedParentCanvas == null) _cachedParentCanvas = GetComponentInParent<Canvas>();
            float scaleFactor = (_cachedParentCanvas != null && _cachedParentCanvas.scaleFactor > 0.01f) ? _cachedParentCanvas.scaleFactor : 1f;
            float logicalW = w / scaleFactor;
            float logicalH = h / scaleFactor;

            // Never highlight fullscreen/oversized container panels (only small HUD widgets/buttons)
            if (logicalW < 10f || logicalH < 10f || logicalW > 650f || logicalH > 420f)
            {
                if (_highlightRing.gameObject.activeSelf) _highlightRing.gameObject.SetActive(false);
                return;
            }

            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5.5f) * 0.07f;

            _highlightRing.position = center;
            _highlightRing.sizeDelta = new Vector2(logicalW + 22f, logicalH + 22f) * pulse;

            float alpha = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f));
            if (_highlightSpriteImage != null)
            {
                _highlightSpriteImage.color = new Color(1f, 1f, 1f, alpha);
            }
            else
            {
                Color edgeCol = new Color(1f, 0.86f, 0.22f, alpha);
                for (int i = 0; i < _highlightEdges.Length; i++)
                {
                    if (_highlightEdges[i] != null) _highlightEdges[i].color = edgeCol;
                }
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
                    return null;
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
        //  Procedural Fallback UI (Only used when no Prefab/Scene instance exists)
        // =========================================================================

        private void BuildFallbackUI()
        {
            _usesAuthoredLayout = false;
            _font = ResolveSharedFont();

            Color cardBg = new Color(0.16f, 0.08f, 0.22f, 0.92f);
            Color borderCol = new Color(0.96f, 0.82f, 0.32f, 0.95f);
            Color accentGold = new Color(1.0f, 0.84f, 0.28f, 1f);
            Color skipBg = new Color(0.48f, 0.14f, 0.20f, 0.95f);

            mainCard = CreateBorderedCard(transform, "MainCard", new Vector2(24f, -255f), new Vector2(440f, 225f), cardBg, borderCol);

            headerText = CreateLabel(mainCard, "Header_Text", "TUTORIAL  1 / 10", 19f, FontStyles.Bold, accentGold, TextAlignmentOptions.Left);
            SetRect(headerText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-106f, -10f));

            skipButton = CreateCompactButton(mainCard, "Skip_Button", "SKIP", skipBg, Color.white, 16f, HandleSkipClicked);
            RectTransform skipRt = skipButton.GetComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1f, 1f);
            skipRt.anchorMax = new Vector2(1f, 1f);
            skipRt.pivot = new Vector2(1f, 1f);
            skipRt.anchoredPosition = new Vector2(-12f, -10f);
            skipRt.sizeDelta = new Vector2(82f, 30f);

            titleText = CreateLabel(mainCard, "Title_Text", "MOVE AND AIM", 24f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 16f;
            titleText.fontSizeMax = 24f;
            SetRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -74f), new Vector2(-16f, -40f));

            hintText = CreateLabel(mainCard, "Hint_Text", "Move around with [W A S D]", 18f, FontStyles.Normal, new Color(0.92f, 0.90f, 0.96f, 1f), TextAlignmentOptions.TopLeft);
            hintText.textWrappingMode = TextWrappingModes.Normal;
            hintText.enableAutoSizing = true;
            hintText.fontSizeMin = 13f;
            hintText.fontSizeMax = 18f;
            SetRect(hintText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -138f), new Vector2(-16f, -78f));

            keysText = CreateLabel(mainCard, "Keys_Text", "[W]  [A]  [S]  [D]", 17f, FontStyles.Bold, accentGold, TextAlignmentOptions.Left);
            SetRect(keysText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 48f), new Vector2(-16f, 76f));

            GameObject progGo = new GameObject("ProgressBar");
            progGo.transform.SetParent(mainCard, false);
            RectTransform progRt = progGo.AddComponent<RectTransform>();
            SetRect(progRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 12f), new Vector2(-16f, 44f));
            progressBarRoot = progGo;

            GameObject barBg = new GameObject("BarBG");
            barBg.transform.SetParent(progRt, false);
            Image bgImg = barBg.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.04f, 0.12f, 0.95f);
            bgImg.raycastTarget = false;
            SetRect(barBg.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 10f));

            GameObject barFill = new GameObject("Progress_Fill");
            barFill.transform.SetParent(barBg.transform, false);
            progressFill = barFill.AddComponent<Image>();
            progressFill.color = accentGold;
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillAmount = 0f;
            progressFill.raycastTarget = false;
            SetRect(barFill.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            progressText = CreateLabel(progRt, "Progress_Text", "PROGRESS: 0 / 6", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            SetRect(progressText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 12f), new Vector2(0f, 2f));

            Color tipBg = new Color(0.11f, 0.14f, 0.24f, 0.92f);
            Color tipBorder = new Color(0.35f, 0.80f, 1.0f, 0.95f);
            tipCard = CreateBorderedCard(transform, "TipCard", new Vector2(24f, -495f), new Vector2(440f, 165f), tipBg, tipBorder);

            tipTitleText = CreateLabel(tipCard, "TipTitle_Text", "TIP: BUILDING SHELTER", 20f, FontStyles.Bold, tipBorder, TextAlignmentOptions.Left);
            tipTitleText.enableAutoSizing = true;
            tipTitleText.fontSizeMin = 14f;
            tipTitleText.fontSizeMax = 20f;
            SetRect(tipTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -38f), new Vector2(-106f, -10f));

            tipGotItButton = CreateCompactButton(tipCard, "GotIt_Button", "GOT IT", new Color(0.18f, 0.45f, 0.62f, 0.95f), Color.white, 15f, HandleTipGotItClicked);
            RectTransform gotRt = tipGotItButton.GetComponent<RectTransform>();
            gotRt.anchorMin = new Vector2(1f, 1f);
            gotRt.anchorMax = new Vector2(1f, 1f);
            gotRt.pivot = new Vector2(1f, 1f);
            gotRt.anchoredPosition = new Vector2(-12f, -10f);
            gotRt.sizeDelta = new Vector2(86f, 28f);

            tipBodyText = CreateLabel(tipCard, "TipBody_Text", "", 16f, FontStyles.Normal, new Color(0.92f, 0.95f, 1f, 1f), TextAlignmentOptions.TopLeft);
            tipBodyText.textWrappingMode = TextWrappingModes.Normal;
            tipBodyText.enableAutoSizing = true;
            tipBodyText.fontSizeMin = 12f;
            tipBodyText.fontSizeMax = 16f;
            SetRect(tipBodyText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(14f, 34f), new Vector2(-14f, -42f));

            tipKeysText = CreateLabel(tipCard, "TipKeys_Text", "", 15f, FontStyles.Bold, accentGold, TextAlignmentOptions.Left);
            SetRect(tipKeysText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 8f), new Vector2(-14f, 32f));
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
