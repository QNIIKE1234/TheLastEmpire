using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// GuideBookUI - In-game Survival Guidebook HUD on the Gameplay screen.
    /// - Shows a sleek [G] GUIDE button on the Gameplay HUD (hidden in MainMenu).
    /// - Opens a stylized comic-bold searchable Guidebook modal with 6 tabs:
    ///   LOOT MAP, MATERIALS, WEAPONS, SURVIVAL, MONSTERS, CONTROLS.
    /// - Pulls real item icons from ItemDatabase at runtime.
    /// - Strictly local-player UI (never pauses Time.timeScale, 100% Online Co-op safe).
    /// - Implements IPopUp so [ESC] and HUDNavigationManager panel switching work seamlessly.
    /// </summary>
    public class GuideBookUI : MonoBehaviour, IPopUp
    {
        public static GuideBookUI Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        private enum GuideTab
        {
            LootMap = 0,
            Materials = 1,
            Weapons = 2,
            Survival = 3,
            Monsters = 4,
            Controls = 5
        }

        private readonly struct GuideEntry
        {
            public readonly GuideTab tab;
            public readonly string title;
            public readonly string tag;
            public readonly string detail;
            public readonly string iconItemName;
            public readonly Color accent;

            public GuideEntry(GuideTab tab, string title, string tag, string detail, string iconItemName, Color accent)
            {
                this.tab = tab;
                this.title = title;
                this.tag = tag;
                this.detail = detail;
                this.iconItemName = iconItemName;
                this.accent = accent;
            }
        }

        private static readonly string[] TabLabels =
        {
            "LOOT MAP",
            "MATERIALS",
            "WEAPONS",
            "SURVIVAL",
            "MONSTERS",
            "CONTROLS"
        };

        // Comic-bold palette matching The Last Empire HUD
        private static readonly Color ColBackdrop = new Color(0.05f, 0.03f, 0.08f, 0.72f);
        private static readonly Color ColBorderGold = new Color(0.95f, 0.78f, 0.28f, 1.0f);
        private static readonly Color ColPanelBg = new Color(0.11f, 0.08f, 0.16f, 0.98f);
        private static readonly Color ColHeaderBg = new Color(0.17f, 0.11f, 0.24f, 1.0f);
        private static readonly Color ColCardBg = new Color(0.16f, 0.12f, 0.23f, 0.96f);
        private static readonly Color ColCardHover = new Color(0.22f, 0.16f, 0.31f, 0.98f);
        private static readonly Color ColTabIdle = new Color(0.20f, 0.14f, 0.28f, 1.0f);
        private static readonly Color ColTabActive = new Color(0.95f, 0.76f, 0.24f, 1.0f);
        private static readonly Color ColTextLight = new Color(0.98f, 0.95f, 0.88f, 1.0f);
        private static readonly Color ColTextMuted = new Color(0.76f, 0.73f, 0.82f, 1.0f);
        private static readonly Color ColTextDark = new Color(0.12f, 0.08f, 0.16f, 1.0f);

        private Canvas _canvas;
        private GameObject _hudButtonObj;
        private GameObject _modalRoot;
        private TMP_InputField _searchInput;
        private TMP_Text _resultCountText;
        private RectTransform _contentRect;
        private ScrollRect _scrollRect;
        private readonly Button[] _tabButtons = new Button[6];
        private readonly Image[] _tabBgImages = new Image[6];
        private readonly TMP_Text[] _tabTexts = new TMP_Text[6];
        private readonly List<GameObject> _spawnedCards = new List<GameObject>(64);

        private TMP_FontAsset _font;
        private GuideTab _currentTab = GuideTab.LootMap;
        private string _searchQuery = "";
        private bool _isOpen = false;
        private bool _isBuilt = false;

        public bool IsOpen => _isOpen;
        public bool IsSearchFocused => _isOpen && _searchInput != null && _searchInput.isFocused;

        private static List<GuideEntry> s_entries;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("[GuideBookUI]");
            DontDestroyOnLoad(go);
            go.AddComponent<GuideBookUI>();
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            EnsureEntries();
            EnsureBuilt();
            RefreshSceneVisibility();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CloseImmediate();
            RefreshSceneVisibility();
        }

        private static bool IsGameplaySceneActive()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName)) return false;
            return sceneName.IndexOf("Gameplay", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RefreshSceneVisibility()
        {
            bool gameplay = IsGameplaySceneActive();
            if (_hudButtonObj != null && _hudButtonObj.activeSelf != gameplay)
            {
                _hudButtonObj.SetActive(gameplay);
            }
            if (!gameplay && _isOpen)
            {
                CloseImmediate();
            }
        }

        private void Update()
        {
            if (!IsGameplaySceneActive()) return;

            bool gPressed = Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.G)) gPressed = true;
#endif
            if (gPressed && !HUDNavigationManager.IsTypingInInputField())
            {
                Toggle();
            }
        }

        public void Toggle()
        {
            if (_isOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (!IsGameplaySceneActive()) return;
            EnsureBuilt();
            if (_isOpen) return;

            HUDNavigationManager.Instance?.CloseOtherMainPanelsFromExternal(keepGuideBook: true);

            _isOpen = true;
            if (_modalRoot != null) _modalRoot.SetActive(true);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Push(this);
            }

            RebuildList();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_searchInput != null && _searchInput.isFocused)
            {
                _searchInput.DeactivateInputField();
            }
            if (_modalRoot != null) _modalRoot.SetActive(false);

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Remove(this);
            }
        }

        public void CloseImmediate()
        {
            _isOpen = false;
            if (_modalRoot != null) _modalRoot.SetActive(false);
            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Remove(this);
            }
        }

        public void ClosePopUp()
        {
            Close();
        }

        // =========================================================================
        //  UI Construction (Comic-Bold Gameplay HUD Button + Searchable Modal)
        // =========================================================================

        private void ResolveFont()
        {
            if (_font != null) return;
            TMP_Text existing = FindFirstObjectByType<TMP_Text>(FindObjectsInactive.Include);
            if (existing != null && existing.font != null)
            {
                _font = existing.font;
            }
            if (_font == null)
            {
                _font = TMP_Settings.defaultFontAsset;
            }
        }

        private void EnsureBuilt()
        {
            if (_isBuilt && _canvas != null) return;
            ResolveFont();

            GameObject canvasObj = new GameObject("GuideBook_Canvas");
            canvasObj.transform.SetParent(transform, false);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 115; // Above Gameplay HUD (100), below PopUp critical dialogs

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            BuildHudToggleButton(canvasObj.transform);
            BuildModalPanel(canvasObj.transform);

            _isBuilt = true;
            _modalRoot.SetActive(false);
        }

        private void BuildHudToggleButton(Transform parent)
        {
            // Compact comic-styled [G] GUIDE button neatly positioned left of the bottom-right HUD bar
            GameObject outer = new GameObject("GuideBook_HudButton");
            outer.transform.SetParent(parent, false);
            RectTransform rt = outer.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-345f, 22f);
            rt.sizeDelta = new Vector2(118f, 52f);

            Image borderImg = outer.AddComponent<Image>();
            borderImg.color = ColBorderGold;

            Button btn = outer.AddComponent<Button>();
            btn.targetGraphic = borderImg;
            btn.onClick.AddListener(Toggle);

            // Inner plum fill
            GameObject inner = new GameObject("Fill");
            inner.transform.SetParent(outer.transform, false);
            RectTransform irt = inner.AddComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(3f, 3f);
            irt.offsetMax = new Vector2(-3f, -3f);
            Image fillImg = inner.AddComponent<Image>();
            fillImg.color = ColHeaderBg;
            fillImg.raycastTarget = false;

            // Keycap badge [G]
            GameObject keyObj = new GameObject("KeyBadge");
            keyObj.transform.SetParent(inner.transform, false);
            RectTransform krt = keyObj.AddComponent<RectTransform>();
            krt.anchorMin = new Vector2(0f, 0.5f);
            krt.anchorMax = new Vector2(0f, 0.5f);
            krt.pivot = new Vector2(0f, 0.5f);
            krt.anchoredPosition = new Vector2(8f, 0f);
            krt.sizeDelta = new Vector2(28f, 28f);
            Image keyImg = keyObj.AddComponent<Image>();
            keyImg.color = ColBorderGold;
            keyImg.raycastTarget = false;

            TMP_Text keyTxt = CreateText(keyObj.transform, "G", 17f, ColTextDark, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(keyTxt.rectTransform, 0f, 0f);

            // Label "GUIDE"
            TMP_Text lbl = CreateText(inner.transform, "GUIDE", 18f, ColTextLight, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            RectTransform lrt = lbl.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.offsetMin = new Vector2(42f, 0f);
            lrt.offsetMax = new Vector2(-6f, 0f);

            _hudButtonObj = outer;
        }

        private void BuildModalPanel(Transform parent)
        {
            _modalRoot = new GameObject("GuideBook_Modal");
            _modalRoot.transform.SetParent(parent, false);
            RectTransform rootRt = _modalRoot.AddComponent<RectTransform>();
            StretchFull(rootRt, 0f, 0f);

            // Clickable dim backdrop to close
            Image backdrop = _modalRoot.AddComponent<Image>();
            backdrop.color = ColBackdrop;
            Button bgCloseBtn = _modalRoot.AddComponent<Button>();
            bgCloseBtn.transition = Selectable.Transition.None;
            bgCloseBtn.onClick.AddListener(Close);

            // Outer Gold Comic Frame
            GameObject frame = new GameObject("Frame");
            frame.transform.SetParent(_modalRoot.transform, false);
            RectTransform frt = frame.AddComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.5f, 0.5f);
            frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.pivot = new Vector2(0.5f, 0.5f);
            frt.sizeDelta = new Vector2(1280f, 780f);
            Image frameImg = frame.AddComponent<Image>();
            frameImg.color = ColBorderGold;

            // Inner Main Panel
            GameObject panel = new GameObject("Panel");
            panel.transform.SetParent(frame.transform, false);
            RectTransform prt = panel.AddComponent<RectTransform>();
            StretchFull(prt, 5f, 5f);
            Image panelImg = panel.AddComponent<Image>();
            panelImg.color = ColPanelBg;

            // --- Header Bar ---
            GameObject header = new GameObject("Header");
            header.transform.SetParent(panel.transform, false);
            RectTransform hrt = header.AddComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = Vector2.zero;
            hrt.sizeDelta = new Vector2(0f, 76f);
            Image headerImg = header.AddComponent<Image>();
            headerImg.color = ColHeaderBg;

            TMP_Text titleTxt = CreateText(header.transform, "SURVIVAL GUIDEBOOK", 32f, ColBorderGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            titleTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            titleTxt.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            titleTxt.rectTransform.offsetMin = new Vector2(28f, 0f);
            titleTxt.rectTransform.offsetMax = Vector2.zero;

            // Search Input Box
            BuildSearchInput(header.transform);

            // Close Button [X]
            GameObject closeObj = new GameObject("CloseButton");
            closeObj.transform.SetParent(header.transform, false);
            RectTransform crt = closeObj.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = new Vector2(-18f, 0f);
            crt.sizeDelta = new Vector2(46f, 46f);
            Image closeImg = closeObj.AddComponent<Image>();
            closeImg.color = new Color(0.76f, 0.20f, 0.22f, 1f);
            Button closeBtn = closeObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(Close);
            TMP_Text closeTxt = CreateText(closeObj.transform, "X", 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(closeTxt.rectTransform, 0f, 0f);

            // --- Tab Bar ---
            GameObject tabBar = new GameObject("TabBar");
            tabBar.transform.SetParent(panel.transform, false);
            RectTransform trt = tabBar.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -84f);
            trt.sizeDelta = new Vector2(-40f, 48f);

            HorizontalLayoutGroup hlg = tabBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < TabLabels.Length; i++)
            {
                int idx = i;
                GameObject tObj = new GameObject($"Tab_{TabLabels[i]}");
                tObj.transform.SetParent(tabBar.transform, false);
                Image tBg = tObj.AddComponent<Image>();
                tBg.color = ColTabIdle;
                Button tBtn = tObj.AddComponent<Button>();
                tBtn.targetGraphic = tBg;
                tBtn.onClick.AddListener(() => SelectTab((GuideTab)idx));

                TMP_Text tTxt = CreateText(tObj.transform, TabLabels[i], 18f, ColTextLight, TextAlignmentOptions.Center, FontStyles.Bold);
                StretchFull(tTxt.rectTransform, 4f, 4f);

                _tabButtons[i] = tBtn;
                _tabBgImages[i] = tBg;
                _tabTexts[i] = tTxt;
            }

            // --- Result Count / Tip Subheader ---
            GameObject subObj = new GameObject("SubHeader");
            subObj.transform.SetParent(panel.transform, false);
            RectTransform subRt = subObj.AddComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -138f);
            subRt.sizeDelta = new Vector2(-48f, 28f);

            _resultCountText = CreateText(subObj.transform, "", 16f, ColTextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            StretchFull(_resultCountText.rectTransform, 0f, 0f);

            // --- Scroll View ---
            GameObject scrollObj = new GameObject("ScrollView");
            scrollObj.transform.SetParent(panel.transform, false);
            RectTransform srt = scrollObj.AddComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(20f, 44f);
            srt.offsetMax = new Vector2(-20f, -170f);

            Image scrollBg = scrollObj.AddComponent<Image>();
            scrollBg.color = new Color(0.08f, 0.06f, 0.12f, 0.85f);

            _scrollRect = scrollObj.AddComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.scrollSensitivity = 36f;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;

            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollObj.transform, false);
            RectTransform vrt = viewport.AddComponent<RectTransform>();
            StretchFull(vrt, 6f, 6f);
            Image vpImg = viewport.AddComponent<Image>();
            vpImg.color = Color.white;
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            _contentRect = content.AddComponent<RectTransform>();
            _contentRect.anchorMin = new Vector2(0f, 1f);
            _contentRect.anchorMax = new Vector2(1f, 1f);
            _contentRect.pivot = new Vector2(0.5f, 1f);
            _contentRect.anchoredPosition = Vector2.zero;
            _contentRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(10, 10, 10, 14);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect.viewport = vrt;
            _scrollRect.content = _contentRect;

            // --- Footer Bar ---
            TMP_Text footer = CreateText(panel.transform, "Press [G] or [ESC] to close  |  Search works across all tabs  |  Co-op Safe (No Pause)", 15f, ColTextMuted, TextAlignmentOptions.Center, FontStyles.Normal);
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            footer.rectTransform.sizeDelta = new Vector2(0f, 28f);

            UpdateTabVisuals();
        }

        private void BuildSearchInput(Transform header)
        {
            GameObject searchBgObj = new GameObject("SearchInput");
            searchBgObj.transform.SetParent(header, false);
            RectTransform rt = searchBgObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-80f, 0f);
            rt.sizeDelta = new Vector2(380f, 44f);

            Image bg = searchBgObj.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.06f, 0.13f, 1f);

            GameObject textArea = new GameObject("TextArea");
            textArea.transform.SetParent(searchBgObj.transform, false);
            RectTransform tart = textArea.AddComponent<RectTransform>();
            StretchFull(tart, 14f, 6f);
            textArea.AddComponent<RectMask2D>();

            TMP_Text placeholder = CreateText(textArea.transform, "Search item, container, boss...", 17f, new Color(0.58f, 0.55f, 0.65f, 0.9f), TextAlignmentOptions.MidlineLeft, FontStyles.Italic);
            StretchFull(placeholder.rectTransform, 0f, 0f);

            TMP_Text inputText = CreateText(textArea.transform, "", 18f, ColTextLight, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            StretchFull(inputText.rectTransform, 0f, 0f);

            _searchInput = searchBgObj.AddComponent<TMP_InputField>();
            _searchInput.textViewport = tart;
            _searchInput.textComponent = inputText;
            _searchInput.placeholder = placeholder;
            _searchInput.characterLimit = 40;
            _searchInput.onValueChanged.AddListener(OnSearchChanged);
        }

        private void SelectTab(GuideTab tab)
        {
            _currentTab = tab;
            if (_searchInput != null && !string.IsNullOrEmpty(_searchInput.text))
            {
                _searchInput.SetTextWithoutNotify("");
                _searchQuery = "";
            }
            UpdateTabVisuals();
            RebuildList();
        }

        private void OnSearchChanged(string value)
        {
            _searchQuery = string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
            RebuildList();
        }

        private void UpdateTabVisuals()
        {
            for (int i = 0; i < _tabBgImages.Length; i++)
            {
                bool active = (int)_currentTab == i;
                if (_tabBgImages[i] != null) _tabBgImages[i].color = active ? ColTabActive : ColTabIdle;
                if (_tabTexts[i] != null) _tabTexts[i].color = active ? ColTextDark : ColTextLight;
            }
        }

        private void RebuildList()
        {
            if (_contentRect == null) return;
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null) Destroy(_spawnedCards[i]);
            }
            _spawnedCards.Clear();

            bool isSearching = !string.IsNullOrEmpty(_searchQuery);
            string qLower = _searchQuery.ToLowerInvariant();
            int shownCount = 0;

            for (int i = 0; i < s_entries.Count; i++)
            {
                GuideEntry e = s_entries[i];
                if (isSearching)
                {
                    bool match = e.title.ToLowerInvariant().Contains(qLower) ||
                                 e.tag.ToLowerInvariant().Contains(qLower) ||
                                 e.detail.ToLowerInvariant().Contains(qLower);
                    if (!match) continue;
                }
                else
                {
                    if (e.tab != _currentTab) continue;
                }

                CreateEntryCard(e);
                shownCount++;
            }

            if (_resultCountText != null)
            {
                _resultCountText.text = isSearching
                    ? $"Search results for \"{_searchQuery}\": {shownCount} entries found across all tabs"
                    : $"{TabLabels[(int)_currentTab]}  -  Showing {shownCount} entries";
            }

            if (_scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void CreateEntryCard(GuideEntry entry)
        {
            GameObject card = new GameObject($"Card_{entry.title}");
            card.transform.SetParent(_contentRect, false);
            Image bg = card.AddComponent<Image>();
            bg.color = ColCardBg;

            LayoutElement le = card.AddComponent<LayoutElement>();
            le.minHeight = 84f;
            le.preferredHeight = 88f;

            // Left color accent bar
            GameObject accentObj = new GameObject("Accent");
            accentObj.transform.SetParent(card.transform, false);
            RectTransform art = accentObj.AddComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(0f, 1f);
            art.pivot = new Vector2(0f, 0.5f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(6f, 0f);
            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = entry.accent;
            accentImg.raycastTarget = false;

            // Icon slot (loads real Sprite from ItemDatabase when available!)
            Sprite iconSprite = null;
            if (!string.IsNullOrEmpty(entry.iconItemName) && ItemDatabase.Instance != null)
            {
                ItemData itemData = ItemDatabase.Instance.GetItemByName(entry.iconItemName);
                if (itemData != null) iconSprite = itemData.icon;
            }

            float textLeftX = 22f;
            if (iconSprite != null)
            {
                GameObject iconBg = new GameObject("IconFrame");
                iconBg.transform.SetParent(card.transform, false);
                RectTransform ibrt = iconBg.AddComponent<RectTransform>();
                ibrt.anchorMin = new Vector2(0f, 0.5f);
                ibrt.anchorMax = new Vector2(0f, 0.5f);
                ibrt.pivot = new Vector2(0f, 0.5f);
                ibrt.anchoredPosition = new Vector2(18f, 0f);
                ibrt.sizeDelta = new Vector2(62f, 62f);
                Image ibImg = iconBg.AddComponent<Image>();
                ibImg.color = new Color(0.10f, 0.07f, 0.15f, 1f);
                ibImg.raycastTarget = false;

                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(iconBg.transform, false);
                RectTransform icrt = iconObj.AddComponent<RectTransform>();
                StretchFull(icrt, 5f, 5f);
                Image icImg = iconObj.AddComponent<Image>();
                icImg.sprite = iconSprite;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                textLeftX = 94f;
            }

            // Title + Tag row
            TMP_Text titleTxt = CreateText(card.transform, $"{entry.title}   <color=#F2C94C><size=15>[{entry.tag}]</size></color>", 20f, ColTextLight, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            titleTxt.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            titleTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleTxt.rectTransform.offsetMin = new Vector2(textLeftX, 0f);
            titleTxt.rectTransform.offsetMax = new Vector2(-18f, -10f);

            // Detail text
            TMP_Text detailTxt = CreateText(card.transform, entry.detail, 16f, ColTextMuted, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            detailTxt.textWrappingMode = TextWrappingModes.Normal;
            detailTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            detailTxt.rectTransform.anchorMax = new Vector2(1f, 0.58f);
            detailTxt.rectTransform.offsetMin = new Vector2(textLeftX, 8f);
            detailTxt.rectTransform.offsetMax = new Vector2(-18f, 0f);

            _spawnedCards.Add(card);
        }

        private TMP_Text CreateText(Transform parent, string text, float fontSize, Color color, TextAlignmentOptions align, FontStyles style)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            TMP_Text tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        // =========================================================================
        //  Master Guidebook Data (100% synced with LootContainer, BuildingInterior,
        //  NPCController, CraftingDatabase & Enemy LootDropper!)
        // =========================================================================

        private static void EnsureEntries()
        {
            if (s_entries != null) return;
            s_entries = new List<GuideEntry>(120);

            Color cLoot = new Color(0.95f, 0.78f, 0.28f, 1f);
            Color cMat = new Color(0.45f, 0.78f, 0.96f, 1f);
            Color cWep = new Color(0.94f, 0.36f, 0.30f, 1f);
            Color cSurv = new Color(0.36f, 0.85f, 0.50f, 1f);
            Color cMon = new Color(0.78f, 0.44f, 0.96f, 1f);
            Color cCtrl = new Color(0.98f, 0.62f, 0.24f, 1f);

            // --- TAB 1: LOOT MAP (Context-Specific Containers) ---
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Civilian Vehicles (Sedan / Van / Truck / Bus / Bike / Taxi)", "OUTDOOR", "Drops: Torn Copper Wiring, Copper Wire Spool, Scrap Metal Plate, Rubber Strips, Spring Steel Coil, Hydraulic Piston Bolt, Machine Oil, Refined Fuel Can, Duct Tape, Scrap Leather, Basic Logic Chip, Cassette Tape, Water Bottle. (NO medicine)", "Torn Copper Wiring", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Police Vehicles (Police SUV / Sedan / Motorcycle)", "OUTDOOR", "Drops: Mystery Ammo Box, Torn Copper Wiring, Scrap Metal Plate, Duct Tape, Bandage, Signal Flare, UV Flashbang, Spring Steel Coil, rare Tactical Flashlight / Pistol / Shotgun.", "Ammo", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Fire Truck", "OUTDOOR", "Drops: Water Bottle, Scrap Steel Pipe, Sturdy Rope, Rubber Strips, Refined Fuel Can, Gas Canister, First Aid Kit, Bandage, rare Fire Axe.", "Fire Axe", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Trash Bins & Rusty Drum Stacks", "OUTDOOR & INDOOR", "Pure Crafting Scrap: Scrap Metal Plate, Clean Glass Bottle, Plant Fiber, Rubber Strips, Ceramic Shard, Charcoal Lump, Duct Tape, Industrial Glue, Hardened Resin, Sulfur Powder, Box of Nails, Fuel Can, Gas Canister. (NEVER drops medicine)", "Clean Glass Bottle", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Rubble Piles / Concrete Barricades / Bus Stops", "OUTDOOR", "Construction & Nature Salvage: Rough Stone, Wood Log, Ceramic Shard, Plant Fiber, Scrap Steel Pipe, Box of Nails, Sturdy Rope, Charcoal Lump, Scrap Metal Plate, Hardened Resin. (NEVER drops medicine)", "Rough Stone", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Sandbag Piles & Weapon Racks", "MILITARY", "Drops: Mystery Ammo Box, Gunpowder Mix, Sulfur Powder, Grenade, Signal Flare, UV Flashbang, Scrap Metal Plate, Spring Steel Coil, Reinforced Titanium Plate, Bandage, and Firearms/Melee on Weapon Racks.", "Grenade", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Metal Cabinets / Tool Chests / Steel Racks / Cargo Crates", "INDOOR WAREHOUSE", "Hardware & Wiring: Scrap Metal Plate, Copper Wire Spool, Torn Copper Wiring, Scrap Steel Pipe, Box of Nails, Spring Steel Coil, Industrial Glue, Duct Tape, Hardened Resin, Rubber Strips, Fuel Can, Gas Canister, Basic Logic Chip.", "Copper Wire Spool", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Medical Cabinets & Medical Supply Boxes", "INDOOR CLINIC", "Medical Supplies ONLY: Bandage, First Aid Kit, Potion, Adrenaline Shot, Anti-Panic Sedatives, Clean Water Filter.", "First Aid Kit", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Refrigerators / Coolers / Kitchen Cabinets", "INDOOR HOUSE & SHOP", "Food & Drinks: Canned Food, Water Bottle, Bread, Energy Bar, Hot Black Coffee, Herbal Calming Tea, Clean Glass Bottle, Clean Water Filter.", "Canned Food", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Wardrobes & Footlockers", "INDOOR HOUSE", "Textiles & Gear: Scrap Leather, Sturdy Rope, Torn Infected Cloth, Duct Tape, Nostalgic Cassette Tape, Pack of Cigarettes, Ammo.", "Scrap Leather", cLoot));
            s_entries.Add(new GuideEntry(GuideTab.LootMap, "Desks / Bookshelves / Shop Counters", "INDOOR OFFICE & SHOP", "Drops: Nostalgic Cassette Tape, Industrial Glue, Duct Tape, Basic Logic Chip, Hot Black Coffee, Herbal Calming Tea, Cigarettes (Shop counters also drop Canned Food, Energy Bar, Water Bottle).", "Nostalgic Cassette Tape", cLoot));

            // --- TAB 2: MATERIALS (All Crafting & Building Resources) ---
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Rough Stone", "BUILDING", "Found in: Rubble Piles, Concrete Barricades, Ruined Bus Stops. Used for Campfire, Stone Walls, Heater Stove, Lantern Post.", "Rough Stone", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Wood Log", "BUILDING", "Found in: Rubble Piles, Wooden Barricades, Ruined Houses. Core material for Campfire, Walls, Crates, Planter Boxes, Beds.", "Wood Log", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Plant Fiber", "BUILDING", "Found in: Rubble Piles, Barricades, Bus Stops, Trash Bins & Rusty Drums. Used for Campfire, Walls, Planter Boxes, Rugs.", "Plant Fiber", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Copper Wire Spool", "ELECTRONICS", "Found in: Civilian Vehicles, Metal Cabinets, Tool Chests, Steel Racks, Warehouses. Used for Lamps, Radio, Fridge, Craft Desk, Spike Barricade.", "Copper Wire Spool", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Torn Copper Wiring", "ELECTRONICS", "Found in: Civilian & Police Vehicles, Metal Cabinets, Warehouses, and all Robot enemies.", "Torn Copper Wiring", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Scrap Metal Plate", "METAL", "Found in: Vehicles, Metal Cabinets, Tool Chests, Trash Bins, Rubble Piles, Sandbags, and Robot enemies.", "Scrap Metal Plate", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Scrap Steel Pipe", "METAL", "Found in: Fire Trucks, Metal Cabinets, Tool Chests, Warehouses, Rubble Piles, Barricades.", "Scrap Steel Pipe", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Box of Nails", "HARDWARE", "Found in: Metal Cabinets, Tool Chests, Warehouses, Rubble Piles, Trash Bins. Used for Planter Boxes & Wood Structures.", "Box of Nails", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Duct Tape", "CRAFTING", "Found in: Vehicles, Tool Chests, Trash Bins, Wardrobes, Desks, Corner Shops.", "Duct Tape", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Clean Glass Bottle", "CRAFTING", "Found in: Trash Bins, Rusty Drums, Refrigerators, Kitchens, Corner Shops. Used for Water Purifier, Lamps, CRT TV.", "Clean Glass Bottle", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Sturdy Rope", "CRAFTING", "Found in: Fire Trucks, Wardrobes, Footlockers, Rubble Piles, Barricades. Used for Storage Crates & Rugs.", "Sturdy Rope", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Scrap Leather", "CRAFTING", "Found in: Wardrobes, Footlockers, Civilian Vehicles (car seats). Used for Storage Crates & Wooden Beds.", "Scrap Leather", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Charcoal Lump", "FUEL & GUNPOWDER", "Found in: Trash Bins, Rusty Drums, Rubble Piles, Barricades. Used for Campfire, Lantern Post, Heater Stove, Gunpowder.", "Charcoal Lump", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Sulfur Powder", "MUNITIONS", "Found in: Sandbag Piles, Trash Bins, Rusty Drums. Used for crafting Gunpowder Mix & Explosives.", "Sulfur Powder", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Gunpowder Mix", "MUNITIONS", "Found in: Sandbag Piles, Weapon Racks, Warehouses, or Crafted from Charcoal Lump + Sulfur Powder.", "Gunpowder Mix", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Industrial Glue & Hardened Resin", "CRAFTING", "Found in: Metal Cabinets, Tool Chests, Trash Bins, Desks, Rubble Piles.", "Industrial Glue", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Rubber Strips & Spring Steel Coil", "MECHANICAL", "Found in: Civilian/Police Vehicles, Fire Trucks, Metal Cabinets, Tool Chests, Sandbags, Trash Bins.", "Spring Steel Coil", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Ceramic Shard", "BUILDING", "Found in: Rubble Piles, Concrete Barricades, Trash Bins. Used for Stone & Brick Walls.", "Ceramic Shard", cMat));
            s_entries.Add(new GuideEntry(GuideTab.Materials, "Refined Fuel Can", "FUEL", "Found in: Civilian Vehicles, Fire Trucks, Rusty Drum Stacks, Warehouse Tool Chests.", "Refined Fuel Can", cMat));

            // --- TAB 3: WEAPONS & AMMO ---
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Pistol / Revolver", "SIDEARM", "NPC Shop, Craft [C], Weapon Racks, Ruined Houses, Police Vehicles (Pistol). Starting gear for Phantom (Pistol) & Marksman (Revolver).", "Pistol", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "SMG / Shotgun / Rifle", "PRIMARY FIREARM", "NPC Shop, Craft [C], Weapon Racks, Warehouses, Police Vehicles (Shotgun), ZombieLeader Boss (Rifle). Starting gear: Vanguard (Rifle), Juggernaut (Shotgun).", "Rifle", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Sniper Rifle / Crossbow", "PRECISION", "NPC Shop, Craft [C], Random Stage Events (Sniper). Crossbow is 100% silent (does not alert enemies). Starting gear: Marksman (Sniper), Scavenger (Crossbow).", "Sniper Rifle", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Flamethrower / Rocket Launcher", "HEAVY WEAPON", "NPC Shop, Craft [C], Random Stage Events (Rocket Launcher). Flamethrower uses Gas Canister / Heavy Ammo.", "Flamethrower", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Knife / Baseball Bat / Machete / Fire Axe", "MELEE", "NPC Shop, Craft [C], Weapon Racks, Houses/Warehouses, Fire Truck (Fire Axe: 25% bleed chance).", "Fire Axe", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Katana / Sledgehammer / Spear / Stun Baton / Chainsaw", "SPECIAL MELEE", "NPC Shop, Craft [C]. Katana: 20% 2x Crit cleave. Sledgehammer: shockwave stun. Stun Baton: 30% chain shock. Starting gear: Phantom (Katana), Juggernaut (Sledge), Scavenger (Spear).", "Katana", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Mystery Ammo Box & Specific Ammo", "AMMO", "Mystery Ammo drops from Enemies, Police Cars, Sandbags, Weapon Racks (grants 30% mag of random ammo on pickup). Buy/Craft Pistol, Shotgun, Rifle, Heavy Ammo & Bolts at NPC Shop or [C].", "Ammo", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Gas Canister (Flamethrower Fuel)", "FUEL AMMO", "Buy at NPC Shop (45G), or loot from Fire Trucks, Rusty Drum Stacks, and Warehouse Tool Chests.", "Gas Canister", cWep));
            s_entries.Add(new GuideEntry(GuideTab.Weapons, "Grenade", "EXPLOSIVE", "NPC Shop, Craft [C], Sandbag Piles, Weapon Racks, Warehouses.", "Grenade", cWep));

            // --- TAB 4: SURVIVAL (Meds, Food, Crops, Night Gear) ---
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Bandage / First Aid Kit / Potion / Adrenaline Shot", "MEDICAL", "Loot from Medical Cabinets & Clinics (never Trash Bins!), Fire Trucks, Police Cars (Bandage), or buy/craft at NPC Shop / [C].", "First Aid Kit", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Anti-Panic Sedatives / Coffee / Herbal Tea / Cassette / Cigarettes", "SANITY", "Restores Sanity. Find Sedatives in Clinics; Coffee/Tea in Kitchens & Desks; Cassette Tapes in Desks, Wardrobes & Civilian Cars.", "Anti-Panic Sedatives", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Bread / Canned Food / Energy Bar / Cooked Meat / Water Bottle", "FOOD & WATER", "Loot from Refrigerators, Kitchens, Corner Shops, Civilian/Fire Vehicles (Water). Purify water with Water Purifier; cook meat at Campfire; buy at NPC Shop.", "Water Bottle", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Planter Crops (Lime, Potato, Tomato, Carrot, Strawberry)", "FARMING", "Craft Planter Boxes [C] (Wood Log + Plant Fiber + Nails), place at base, and press [E] to harvest repeatedly. Grows +35% faster during Rain!", "Strawberry", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Tactical Flashlight (120G)", "NIGHT GEAR", "Buy at NPC Shop or rare Police Car drop. Projects 3D beam & expands personal halo +25% (Co-op synced). Range -25% when battery < 25%. Activate from Inventory [TAB].", "Tactical Flashlight", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Night Vision Goggles (380G) & Thermal Bio-Visor (420G)", "NIGHT GEAR", "Buy at NPC Shop. NVG clears night darkness inside oval lens; Thermal Bio-Visor outlines enemies in red through walls & darkness (including invisible aliens!). Local view only.", "Night Vision Goggles", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Signal Flare (95G) & UV Flashbang (140G)", "TACTICAL", "Buy at NPC Shop or loot Police Cars & Sandbags. Drag onto QuickSlot 1-5! Flare lights up the stage from the sky for 2 min (Co-op synced).", "Signal Flare", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Backpack Expansion", "UPGRADE", "Available in NPC ShopUI to permanently expand inventory carrying slots.", "Backpack Expansion", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Campfire vs Lantern / Lamp Night Vision", "BASE LIGHTING", "Campfires open full 100% night vision zones around themselves (up to 12 light sources merge smoothly!). Wooden Lantern Posts, Sanity Beacons & Toggleable Lamps open 50% radius.", "Charcoal Lump", cSurv));

            // --- TAB 5: MONSTERS (Faction & Boss Drops) ---
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "Zombie Faction (Normal / Runner / Dog / Boomer / Spitter / Tank)", "ZOMBIE DROPS", "Drops: Contaminated Flesh, Torn Infected Cloth, Rotten Bone Claw, Decayed Infected Fang, Tainted Ichor Vial, Concentrated Virus Strain, Hardened Spine Segment, Toxic Bile Sac, Bread, Ammo, Potion.", "Contaminated Flesh", cMon));
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "ZombieLeader (Boss)", "BOSS EXCLUSIVE", "Drops all Zombie parts + EXCLUSIVE: Pulsing Abomination Heart, Titan Skull Crest, Rifle, Energy Bar, and 50% Weapon Artifact chance (20% Legendary!).", "Pulsing Abomination Heart", cMon));
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "Robot Faction (Normal / Blade / Drone / Gunner / Kamikaze / Laser / Tanker)", "ROBOT DROPS", "Drops: Scrap Metal Plate, Torn Copper Wiring, Hydraulic Piston Bolt, Basic Logic Chip, Synthetic Machine Oil, High-Capacity Capacitor, Reinforced Titanium Plate, Advanced Neural Processor, Ammo.", "Basic Logic Chip", cMon));
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "RobotLeader (Boss)", "BOSS EXCLUSIVE", "Drops all Robot parts + EXCLUSIVE: Miniature Fusion Reactor, Military Overdrive Servo, and 50% Weapon Artifact chance (20% Legendary!).", "Miniature Fusion Reactor", cMon));
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "Alien Faction (Normal / Crawler / Hook / Invisible / Smart / Spitter)", "ALIEN DROPS", "Drops: Chitin Carapace Shard, Phosphorescent Acid Blood, Xeno Nerve Tendril, Cracked Alien Spore Husk, Prismatic Stinger, Bio-Plasma Sac, Chameleon Phase Membrane, Psionic Resonator Gland.", "Chitin Carapace Shard", cMon));
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "AlienLeader (Boss)", "BOSS EXCLUSIVE", "Drops all Alien parts + EXCLUSIVE: Overlord Xenocrystal Core, Gravitational Bio-Organ, and 50% Weapon Artifact chance (20% Legendary!).", "Overlord Xenocrystal Core", cMon));
            s_entries.Add(new GuideEntry(GuideTab.Monsters, "Weapon Artifacts (234+ Upgrades)", "ARTIFACT DROPS", "Normal enemies: 5% drop chance (80% Common / 20% Rare). Bosses: 50% drop chance (50% Common / 30% Rare / 20% Legendary). Equip up to 4 per weapon in [U] Upgrade menu!", "Advanced Neural Processor", cMon));

            // --- TAB 6: CONTROLS & TIPS ---
            s_entries.Add(new GuideEntry(GuideTab.Controls, "Movement & Combat Controls", "CONTROLS", "WASD: Move  |  SHIFT: Operative Signature Skill / Sprint  |  LMB: Shoot / Use QuickSlot  |  RMB / V: Melee Attack  |  R: Reload  |  X: Cycle Melee Weapon  |  Scroll / 1-5: QuickSlots", "", cCtrl));
            s_entries.Add(new GuideEntry(GuideTab.Controls, "Menus & Interaction Hotkeys", "HOTKEYS", "E: Loot / Enter Building / Toggle Lamp / Harvest Crop  |  Q: Talk to NPC  |  TAB: Inventory  |  C: Craft & Build  |  U: Weapon Artifacts  |  G: Survival GuideBook  |  ESC: Close / Settings", "", cCtrl));
            s_entries.Add(new GuideEntry(GuideTab.Controls, "Night Survival & Ruined Interiors", "SURVIVAL TIP", "Ruined buildings outside Survivor Camp are just as dark inside at night as outdoors - bring a Flashlight, NVG, or Lamp! Inhabited Survivor Camps stay clean, safe, and fog-free at night.", "", cCtrl));
            s_entries.Add(new GuideEntry(GuideTab.Controls, "Weather & Base Building Tips", "SURVIVAL TIP", "Rain & Snow extinguish airborne dust and boost Crop Planter growth (+35% in rain), while increasing thirst/sanity drain outdoors - shelter indoors or near a warm Campfire!", "", cCtrl));
        }
    }
}
