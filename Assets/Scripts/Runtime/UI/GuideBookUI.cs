using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// GuideBookUI - Scene-placed Survival Guidebook HUD (attached to GuideBook_HUD in Gameplay_3D).
    /// - All UI objects (GuideBook_HudButton, GuideBook_Modal, Tabs, Search, ScrollView, CardTemplate)
    ///   live directly inside GuideBook_HUD in the Scene so designers can customize sprites, colors,
    ///   fonts, layout, and card styling freely in the Unity Editor.
    /// - Pulls real item icons from ItemDatabase at runtime and clones CardTemplate for every entry.
    /// - Strictly local-player UI (never pauses Time.timeScale, 100% Online Co-op safe).
    /// - Implements IPopUp so [ESC] and HUDNavigationManager panel switching work seamlessly.
    /// </summary>
    public class GuideBookUI : MonoBehaviour, IPopUp
    {
        public static GuideBookUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindExistingInScene();
                }
                return _instance;
            }
        }
        private static GuideBookUI _instance;
        public static bool HasInstance => _instance != null;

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

        private static readonly string[] TabObjectNames =
        {
            "Tab_LootMap",
            "Tab_Materials",
            "Tab_Weapons",
            "Tab_Survival",
            "Tab_Monsters",
            "Tab_Controls"
        };

        [Header("HUD Toggle Button")]
        [Tooltip("Button on Gameplay HUD that opens/closes the GuideBook (e.g. [G] GUIDE).")]
        [SerializeField] private Button hudToggleButton;

        [Header("Modal Root & Controls")]
        [Tooltip("Main popup container toggled on/off when opening or closing the GuideBook.")]
        [SerializeField] private GameObject modalRoot;
        [Tooltip("Optional full-screen dim backdrop button behind the frame to close on outside click.")]
        [SerializeField] private Button backdropCloseButton;
        [Tooltip("Close [X] button in the modal header.")]
        [SerializeField] private Button closeButton;

        [Header("Search & Status")]
        [SerializeField] private TMP_InputField searchInput;
        [SerializeField] private TMP_Text resultCountText;

        [Header("Category Tabs (6 Tabs: LootMap, Materials, Weapons, Survival, Monsters, Controls)")]
        [SerializeField] private Button[] tabButtons = new Button[6];
        [SerializeField] private bool applyTabSelectionColors = true;
        [SerializeField] private Color tabIdleColor = new Color(0.20f, 0.14f, 0.28f, 1.0f);
        [SerializeField] private Color tabActiveColor = new Color(0.95f, 0.76f, 0.24f, 1.0f);
        [SerializeField] private Color tabIdleTextColor = new Color(0.98f, 0.95f, 0.88f, 1.0f);
        [SerializeField] private Color tabActiveTextColor = new Color(0.12f, 0.08f, 0.16f, 1.0f);

        [Header("Content Scroll List & Customizable Card Template")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform contentRect;
        [Tooltip("Editable sample card inside Content. Style this object in the Scene - GuideBookUI clones it for every entry!")]
        [SerializeField] private GameObject cardTemplate;
        [SerializeField] private bool tintCardAccentBar = true;

        private readonly Image[] _tabBgImages = new Image[6];
        private readonly TMP_Text[] _tabTexts = new TMP_Text[6];
        private readonly List<GameObject> _spawnedCards = new List<GameObject>(64);

        private GuideTab _currentTab = GuideTab.LootMap;
        private string _searchQuery = "";
        private bool _isOpen = false;
        private bool _listenersWired = false;

        public bool IsOpen => _isOpen;
        public bool IsSearchFocused => _isOpen && searchInput != null && searchInput.isFocused;

        private static List<GuideEntry> s_entries;

        private static GuideBookUI FindExistingInScene()
        {
            GuideBookUI existing = FindFirstObjectByType<GuideBookUI>(FindObjectsInactive.Include);
            if (existing != null) return existing;

            GameObject hudObj = GameObject.Find("GuideBook_HUD");
            if (hudObj != null)
            {
                GuideBookUI comp = hudObj.GetComponent<GuideBookUI>();
                if (comp == null) comp = hudObj.AddComponent<GuideBookUI>();
                return comp;
            }
            return null;
        }

        private void Awake()
        {
            if (_instance == null || _instance == this)
            {
                _instance = this;
            }

            EnsureEntries();
            AutoBindReferences();
            WireListeners();

            if (cardTemplate != null)
            {
                cardTemplate.SetActive(false);
            }

            CloseImmediate();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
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
            AutoBindReferences();
            WireListeners();
            if (_isOpen) return;

            HUDNavigationManager.Instance?.CloseOtherMainPanelsFromExternal(keepGuideBook: true);

            _isOpen = true;
            if (modalRoot != null) modalRoot.SetActive(true);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Push(this);
            }

            UpdateTabVisuals();
            RebuildList();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (searchInput != null && searchInput.isFocused)
            {
                searchInput.DeactivateInputField();
            }
            if (modalRoot != null) modalRoot.SetActive(false);

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Remove(this);
            }
        }

        public void CloseImmediate()
        {
            _isOpen = false;
            if (searchInput != null && searchInput.isFocused)
            {
                searchInput.DeactivateInputField();
            }
            if (modalRoot != null) modalRoot.SetActive(false);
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
        //  Reference Auto-Bind (Respects Inspector Overrides First)
        // =========================================================================

        private void AutoBindReferences()
        {
            if (hudToggleButton == null)
            {
                Transform t = FindChildRecursive(transform, "GuideBook_HudButton");
                if (t != null) hudToggleButton = t.GetComponent<Button>();
            }
            if (modalRoot == null)
            {
                Transform t = FindChildRecursive(transform, "GuideBook_Modal");
                if (t != null) modalRoot = t.gameObject;
            }
            if (backdropCloseButton == null && modalRoot != null)
            {
                Transform t = FindChildRecursive(modalRoot.transform, "Backdrop");
                if (t != null) backdropCloseButton = t.GetComponent<Button>();
            }
            if (closeButton == null && modalRoot != null)
            {
                Transform t = FindChildRecursive(modalRoot.transform, "CloseButton");
                if (t != null) closeButton = t.GetComponent<Button>();
            }
            if (searchInput == null && modalRoot != null)
            {
                Transform t = FindChildRecursive(modalRoot.transform, "SearchInput");
                if (t != null) searchInput = t.GetComponent<TMP_InputField>();
            }
            if (resultCountText == null && modalRoot != null)
            {
                Transform t = FindChildRecursive(modalRoot.transform, "ResultCount");
                if (t != null) resultCountText = t.GetComponent<TMP_Text>();
            }
            if (scrollRect == null && modalRoot != null)
            {
                Transform t = FindChildRecursive(modalRoot.transform, "ScrollArea");
                if (t != null) scrollRect = t.GetComponent<ScrollRect>();
            }
            if (contentRect == null)
            {
                if (scrollRect != null && scrollRect.content != null)
                {
                    contentRect = scrollRect.content;
                }
                else if (modalRoot != null)
                {
                    Transform t = FindChildRecursive(modalRoot.transform, "Content");
                    if (t != null) contentRect = t as RectTransform;
                }
            }
            if (cardTemplate == null && contentRect != null)
            {
                Transform t = contentRect.Find("CardTemplate");
                if (t != null) cardTemplate = t.gameObject;
            }

            if (tabButtons == null || tabButtons.Length != 6)
            {
                tabButtons = new Button[6];
            }
            for (int i = 0; i < 6; i++)
            {
                if (tabButtons[i] == null && modalRoot != null)
                {
                    Transform t = FindChildRecursive(modalRoot.transform, TabObjectNames[i]);
                    if (t != null) tabButtons[i] = t.GetComponent<Button>();
                }
                if (tabButtons[i] != null)
                {
                    _tabBgImages[i] = tabButtons[i].GetComponent<Image>();
                    _tabTexts[i] = tabButtons[i].GetComponentInChildren<TMP_Text>(true);
                }
            }
        }

        private void WireListeners()
        {
            if (_listenersWired) return;
            _listenersWired = true;

            if (hudToggleButton != null)
            {
                hudToggleButton.onClick.RemoveListener(Toggle);
                hudToggleButton.onClick.AddListener(Toggle);
            }
            if (backdropCloseButton != null)
            {
                backdropCloseButton.onClick.RemoveListener(Close);
                backdropCloseButton.onClick.AddListener(Close);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
                closeButton.onClick.AddListener(Close);
            }
            if (searchInput != null)
            {
                searchInput.onValueChanged.RemoveListener(OnSearchChanged);
                searchInput.onValueChanged.AddListener(OnSearchChanged);
            }
            for (int i = 0; i < 6; i++)
            {
                if (tabButtons[i] == null) continue;
                GuideTab tab = (GuideTab)i;
                tabButtons[i].onClick.AddListener(() => SelectTab(tab));
            }
        }

        private static Transform FindChildRecursive(Transform root, string childName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == childName) return c;
                Transform found = FindChildRecursive(c, childName);
                if (found != null) return found;
            }
            return null;
        }

        // =========================================================================
        //  Tabs, Search & Card Instantiation (From Editable CardTemplate)
        // =========================================================================

        private void SelectTab(GuideTab tab)
        {
            _currentTab = tab;
            if (searchInput != null && !string.IsNullOrEmpty(searchInput.text))
            {
                searchInput.SetTextWithoutNotify("");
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
            if (!applyTabSelectionColors) return;
            for (int i = 0; i < 6; i++)
            {
                bool active = (int)_currentTab == i;
                if (_tabBgImages[i] != null) _tabBgImages[i].color = active ? tabActiveColor : tabIdleColor;
                if (_tabTexts[i] != null) _tabTexts[i].color = active ? tabActiveTextColor : tabIdleTextColor;
            }
        }

        private void RebuildList()
        {
            if (contentRect == null) return;

            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null) Destroy(_spawnedCards[i]);
            }
            _spawnedCards.Clear();

            if (cardTemplate != null && cardTemplate.activeSelf)
            {
                cardTemplate.SetActive(false);
            }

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

                SpawnEntryCard(e);
                shownCount++;
            }

            if (resultCountText != null)
            {
                resultCountText.text = isSearching
                    ? $"Search \"{_searchQuery}\": {shownCount} found"
                    : $"{TabLabels[(int)_currentTab]} - {shownCount} entries";
            }

            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void SpawnEntryCard(GuideEntry entry)
        {
            Sprite iconSprite = null;
            if (!string.IsNullOrEmpty(entry.iconItemName) && ItemDatabase.Instance != null)
            {
                ItemData itemData = ItemDatabase.Instance.GetItemByName(entry.iconItemName);
                if (itemData != null) iconSprite = itemData.icon;
            }

            if (cardTemplate != null)
            {
                GameObject card = Instantiate(cardTemplate, contentRect, false);
                card.name = $"Card_{entry.title}";
                card.SetActive(true);

                // Accent bar
                Transform accentTr = FindChildRecursive(card.transform, "AccentBar");
                if (accentTr != null && tintCardAccentBar)
                {
                    Image accentImg = accentTr.GetComponent<Image>();
                    if (accentImg != null) accentImg.color = entry.accent;
                }

                // Icon box
                Transform iconBoxTr = FindChildRecursive(card.transform, "IconBox");
                Transform iconTr = FindChildRecursive(card.transform, "Icon");
                if (iconBoxTr != null)
                {
                    bool hasIcon = iconSprite != null;
                    iconBoxTr.gameObject.SetActive(hasIcon);
                    if (hasIcon && iconTr != null)
                    {
                        Image icImg = iconTr.GetComponent<Image>();
                        if (icImg != null)
                        {
                            icImg.sprite = iconSprite;
                            icImg.preserveAspect = true;
                        }
                    }
                }

                // Title
                Transform titleTr = FindChildRecursive(card.transform, "Title");
                if (titleTr != null)
                {
                    TMP_Text titleTxt = titleTr.GetComponent<TMP_Text>();
                    if (titleTxt != null) titleTxt.text = entry.title;
                }

                // Tag badge
                Transform tagTextTr = FindChildRecursive(card.transform, "TagText");
                if (tagTextTr != null)
                {
                    TMP_Text tagTxt = tagTextTr.GetComponent<TMP_Text>();
                    if (tagTxt != null) tagTxt.text = entry.tag;
                }
                Transform tagBadgeTr = FindChildRecursive(card.transform, "TagBadge");
                if (tagBadgeTr != null && tintCardAccentBar)
                {
                    Image tagImg = tagBadgeTr.GetComponent<Image>();
                    if (tagImg != null)
                    {
                        tagImg.color = new Color(entry.accent.r, entry.accent.g, entry.accent.b, 0.22f);
                    }
                }

                // Detail
                Transform detailTr = FindChildRecursive(card.transform, "Detail");
                if (detailTr != null)
                {
                    TMP_Text detailTxt = detailTr.GetComponent<TMP_Text>();
                    if (detailTxt != null) detailTxt.text = entry.detail;
                }

                _spawnedCards.Add(card);
                return;
            }

            // Fallback if CardTemplate was removed from the scene
            GameObject fallback = new GameObject($"Card_{entry.title}");
            fallback.transform.SetParent(contentRect, false);
            Image bg = fallback.AddComponent<Image>();
            bg.color = new Color(0.16f, 0.12f, 0.23f, 0.96f);
            LayoutElement le = fallback.AddComponent<LayoutElement>();
            le.minHeight = 84f;
            le.preferredHeight = 92f;

            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(fallback.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(16f, 8f);
            trt.offsetMax = new Vector2(-16f, -8f);
            TMP_Text tmp = txtObj.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 16f;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.text = $"<b>{entry.title}</b>  [{entry.tag}]\n{entry.detail}";
            _spawnedCards.Add(fallback);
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
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Tactical Flashlight (120G)", "NIGHT GEAR", "Craft [C] -> Tools (2 Scrap Metal Plate, 1 Torn Copper Wiring, 1 Clean Glass Bottle), buy at NPC Shop, or loot Police Cars. Projects 3D beam & expands halo +25% (Co-op synced). Activate in [TAB].", "Tactical Flashlight", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Night Vision Goggles (380G) & Thermal Bio-Visor (420G)", "NIGHT GEAR", "Craft [C] -> Tools (NVG: 1 Logic Chip, 1 Capacitor, 2 Glass Bottle, 2 Copper Wiring | Thermal: 1 Logic Chip, 1 Psionic Gland, 2 Acid Blood) or buy at NPC Shop. Local view only.", "Night Vision Goggles", cSurv));
            s_entries.Add(new GuideEntry(GuideTab.Survival, "Signal Flare (95G) & UV Flashbang (140G)", "TACTICAL", "Craft [C] -> Consumables (Flare: 1 Steel Pipe, 2 Gunpowder, 1 Sulfur | UV: 1 Scrap Metal, 1 Gunpowder, 1 Bio-Plasma Sac), buy at NPC Shop, or loot Police/Sandbags. Drag onto QuickSlot 1-5!", "Signal Flare", cSurv));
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
