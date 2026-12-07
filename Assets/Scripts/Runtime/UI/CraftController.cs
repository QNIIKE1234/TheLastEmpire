using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

namespace TheLastEmpire
{
    /// <summary>
    /// CraftController — ควบคุมหน้าต่างระบบคราฟต์ (Crafting UI) ทั้งหมด
    /// รองรับ:
    /// - 7 หมวดหมู่ (Building, Utility, Defense, Weapons, Consumables, Tools, Special)
    /// - ช่องค้นหาชื่อไอเทม (Search InputField)
    /// - ดึง CraftThumbnail ลูกใน Container ด้วย GetComponent แล้วเซตข้อมูลผ่าน SetData()
    /// - ระบบแบ่งหน้า (Pagination < 1 > หน้าละ 6 แถวตามรูป UI)
    /// - หักวัตถุดิบสูงสุด 5 ชนิดจาก PlayerInventory และเพิ่มไอเทมที่คราฟต์เข้ากระเป๋าทันที
    /// </summary>
    public class CraftController : MonoBehaviour, IPopUp
    {
        public static CraftController Instance { get; private set; }

        [Header("Database Reference")]
        [Tooltip("อ้างอิง CraftingDatabase (หากเว้นว่างจะดึงจาก CraftingDatabase.Instance อัตโนมัติ)")]
        [SerializeField] private CraftingDatabase craftingDatabase;

        [Header("Main UI References")]
        [Tooltip("GameObject หน้าต่างหลักของระบบคราฟต์ (ใช้เปิด/ปิดหน้าต่าง)")]
        [SerializeField] private GameObject craftPanel;

        [Tooltip("ช่องค้นหาชื่อไอเทมมุมซ้ายบน (Search)")]
        [SerializeField] private TMP_InputField searchInputField;

        [Tooltip("ปุ่ม Back / ปิดหน้าต่างคราฟต์ (Optional)")]
        [UnityEngine.Serialization.FormerlySerializedAs("closeButton")]
        [SerializeField] private Button backButton;

        [Header("Category Buttons (แถบหมวดหมู่ฝั่งซ้าย 8 หมวด)")]
        [SerializeField] private Button buildingTabButton;
        [SerializeField] private Button utilityTabButton;
        [SerializeField] private Button defenseTabButton;
        [SerializeField] private Button weaponsTabButton;
        [SerializeField] private Button consumablesTabButton;
        [SerializeField] private Button toolsTabButton;
        [SerializeField] private Button specialTabButton;
        [SerializeField] private Button artifactTabButton;

        [Header("Category Tab Sprites & Colors (สลับรูปและสีข้อความตอนเลือกหมวดหมู่)")]
        [Tooltip("Sprite ตอนที่ปุ่มหมวดหมู่ถูกเลือก (เช่น กรอบสีเหลืองตามรูป)")]
        [SerializeField] private Sprite selectedTabSprite;

        [Tooltip("Sprite ตอนที่ปุ่มหมวดหมู่ไม่ได้เลือก (เช่น กรอบสีดำตามรูป)")]
        [SerializeField] private Sprite unselectedTabSprite;

        [Tooltip("สีข้อความ TextMeshPro ตอนถูกเลือก (ค่าเริ่มต้น: สีดำ)")]
        [SerializeField] private Color selectedTabTextColor = Color.black;

        [Tooltip("สีข้อความ TextMeshPro ตอนไม่ได้เลือก (ค่าเริ่มต้น: สีขาว)")]
        [SerializeField] private Color unselectedTabTextColor = Color.white;

        [Header("Description Panel (พาเนลแสดงรายละเอียดฝั่งขวา)")]
        [Tooltip("พาเนลแสดงไอคอน ชื่อ และคำอธิบายไอเทมที่เลือกอยู่ฝั่งขวา")]
        [SerializeField] private CraftDescriptionPanel descriptionPanel;

        [Header("Thumbnail Slots (รายการแถวคราฟต์ฝั่งขวา)")]
        [Tooltip("ลากแถว CraftThumbnail ทั้งหมดที่วางอยู่ในหน้าต่าง UI ใส่ที่นี่ (เช่น 6 แถว) เพื่อวนเซตข้อมูลซ้ำ ไม่สร้างใหม่ ไม่เปลือง Memory")]
        [SerializeField] private List<CraftThumbnail> thumbnailSlots = new List<CraftThumbnail>();

        [Tooltip("Transform พ่อที่มีแถว CraftThumbnail เป็นลูก (Optional: หากไม่ลาก thumbnailSlots ระบบจะดึงลูกจาก Container นี้ให้อัตโนมัติ)")]
        [SerializeField] private Transform thumbnailContainer;

        [Header("Pagination (ระบบเปลี่ยนหน้าด้านล่าง < 99 >)")]
        [Tooltip("จำนวนแถวที่แสดงต่อ 1 หน้า (ถ้าปล่อยเป็น 0 หรือไม่ตรง จะอิงตามจำนวน thumbnailSlots อัตโนมัติ)")]
        [SerializeField] private int itemsPerPage = 6;

        [Tooltip("ปุ่มลูกศรย้อนกลับหน้าก่อนหน้า (<)")]
        [SerializeField] private Button prevPageButton;

        [Tooltip("ปุ่มลูกศรไปหน้าถัดไป (>)")]
        [SerializeField] private Button nextPageButton;

        [Tooltip("TMP_Text แสดงเลขหน้าปัจจุบันตรงกลางปุ่มลูกศร")]
        [SerializeField] private TMP_Text pageNumberText;

        [Header("Input Settings")]
        [Tooltip("เปิดให้กดปุ่มลัดคีย์บอร์ดเพื่อเปิด/ปิดหน้าต่างคราฟต์")]
        [SerializeField] private bool enableShortcutKey = true;

        [Tooltip("ปุ่มลัดสำหรับเปิด/ปิดหน้าต่างคราฟต์ (ค่าเริ่มต้น: ปุ่ม C)")]
        [SerializeField] private Key toggleCraftKey = Key.C;

        [Header("Cheat / Debug Settings")]
        [Tooltip("เปิดโหมด Free Craft: คราฟต์ได้ทุกสูตรโดยไม่ต้องมีวัตถุดิบ และไม่หักของออกจากกระเป๋า (สามารถเปิด/ปิดได้ในเมนู Cheat [F1])")]
        [SerializeField] private bool freeCraftMode = false;

        [Tooltip("ปุ่มลัดเสริมสำหรับสลับ Free Craft (ค่าเริ่มต้น None — ย้ายไปควบคุมในเมนู [F1] แล้ว)")]
        [SerializeField] private Key toggleFreeCraftKey = Key.None;

        private readonly List<CraftingRecipe> _filteredRecipes = new List<CraftingRecipe>();

        private CraftingCategory _currentCategory = CraftingCategory.Building;
        private string _currentSearchQuery = string.Empty;
        private int _currentPage = 0;
        private int _totalPages = 1;
        private bool _isOpen = false;

        private CraftingRecipe _selectedRecipe;
        private CraftThumbnail _selectedThumbnail;

        public CraftingRecipe SelectedRecipe => _selectedRecipe;
        public CraftDescriptionPanel DescriptionPanel => descriptionPanel;

        private PlayerInventory _playerInventory;

        public bool IsOpen => _isOpen;
        public bool IsSearchFocused => searchInputField != null && searchInputField.isFocused;
        public CraftingCategory CurrentCategory => _currentCategory;

        public bool FreeCraftMode
        {
            get => freeCraftMode || CraftingDatabase.IsFreeCraft;
            set
            {
                freeCraftMode = value;
                CraftingDatabase.IsFreeCraft = value;
                RefreshActiveThumbnailsState();
            }
        }

        private bool _isOpenedFromWorkbench = false;
        public bool IsOpenedFromWorkbench => _isOpenedFromWorkbench;

        /// <summary>
        /// ตรวจสอบว่าผู้เล่นอยู่ในสถานะใกล้โต๊ะคราฟต์หรือไม่ (เปิดผ่านโต๊ะคราฟต์ หรือยืนใกล้โต๊ะคราฟต์)
        /// หมายเหตุ: ไม่ผูกกับ FreeCraftMode เพื่อให้ระบบซ่อนปุ่ม Building/Defense ทำงานถูกต้องเสมอ
        /// </summary>
        public bool IsAtWorkbench => _isOpenedFromWorkbench || WorkbenchBuilding.IsPlayerNearWorkbench;

        /// <summary>
        /// เงื่อนไขการใช้โต๊ะคราฟต์: Utility คราฟต์ได้หมดไม่ต้องมีโต๊ะคราฟต์ ที่ต้องใช้มีเฉพาะ Building และ Defense
        /// </summary>
        public static bool RequiresWorkbench(CraftingRecipe recipe)
        {
            if (recipe == null) return false;
            return recipe.category == CraftingCategory.Building || recipe.category == CraftingCategory.Defense;
        }

        public event Action<CraftingRecipe> OnRecipeCrafted;

        // =====================================================
        //  Unity Lifecycle
        // =====================================================

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            CraftingDatabase.IsFreeCraft = freeCraftMode;

            if (craftingDatabase == null)
            {
                craftingDatabase = CraftingDatabase.Instance;
            }

            if (descriptionPanel == null && craftPanel != null)
            {
                descriptionPanel = craftPanel.GetComponentInChildren<CraftDescriptionPanel>(true);
            }

            ScanExistingThumbnails();
            BindUIEvents();

            if (craftPanel != null)
            {
                craftPanel.SetActive(false);
            }
        }

        private void Start()
        {
            FindPlayerInventory();
        }

        private bool _lastAtWorkbench = false;

        private void Update()
        {
            if (_isOpen)
            {
                // หากเปิดจากโต๊ะคราฟต์ แต่ผู้เล่นเดินห่างเกินระยะโต๊ะ ให้ยกเลิกสถานะ _isOpenedFromWorkbench ทันที
                if (_isOpenedFromWorkbench && !WorkbenchBuilding.IsPlayerNearWorkbench)
                {
                    _isOpenedFromWorkbench = false;
                }

                bool atBench = IsAtWorkbench;
                if (atBench != _lastAtWorkbench)
                {
                    _lastAtWorkbench = atBench;
                    UpdateWorkbenchCategoryTabsVisibility();
                    UpdateCategoryTabButtons();
                    RebuildFilteredList();
                    RefreshUI();
                }
            }

            if (Keyboard.current == null) return;

            if (!enableShortcutKey) return;

            // ไม่กดเปิดทับถ้าผู้เล่นกำลังพิมพ์ในช่อง Search หรือช่องกรอกข้อความใดๆ อยู่
            if (HUDNavigationManager.IsTypingInInputField()) return;

            if (Keyboard.current[toggleCraftKey].wasPressedThisFrame)
            {
                ToggleCraftMenu();
            }
        }

        [ContextMenu("Toggle Free Craft")]
        public void ToggleFreeCraft()
        {
            FreeCraftMode = !FreeCraftMode;
            Debug.Log($"[CraftController] Free Craft Mode: {(FreeCraftMode ? "ENABLED (เปิดโหมดคราฟต์ฟรี ไม่ต้องมีวัตถุดิบ)" : "DISABLED (ปิดโหมดคราฟต์ฟรี)")}");
            RefreshActiveThumbnailsState();
        }

        private void OnDestroy()
        {
            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged -= HandleInventoryChanged;
            }
        }

        // =====================================================
        //  Setup & Binding
        // =====================================================

        private void BindUIEvents()
        {
            if (buildingTabButton != null)
                buildingTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Building));
            if (utilityTabButton != null)
                utilityTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Utility));
            if (defenseTabButton != null)
                defenseTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Defense));
            if (weaponsTabButton != null)
                weaponsTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Weapons));
            if (consumablesTabButton != null)
                consumablesTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Consumables));
            if (toolsTabButton != null)
                toolsTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Tools));
            if (specialTabButton != null)
                specialTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Special));

            if (artifactTabButton == null)
            {
                Transform catRoot = craftPanel != null ? craftPanel.transform : transform;
                Button[] catBtns = catRoot.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < catBtns.Length; i++)
                {
                    if (catBtns[i] == null) continue;
                    TMP_Text t = catBtns[i].GetComponentInChildren<TMP_Text>(true);
                    if (t != null && t.text != null && t.text.Trim().Equals("Artifact", StringComparison.OrdinalIgnoreCase))
                    {
                        artifactTabButton = catBtns[i];
                        break;
                    }
                }
            }
            if (artifactTabButton != null)
                artifactTabButton.onClick.AddListener(() => SelectCategory(CraftingCategory.Artifact));

            if (prevPageButton != null)
                prevPageButton.onClick.AddListener(PrevPage);
            if (nextPageButton != null)
                nextPageButton.onClick.AddListener(NextPage);
            if (backButton != null)
            {
                backButton.onClick.RemoveListener(CloseCraftMenu);
                backButton.onClick.AddListener(CloseCraftMenu);
            }

            // Auto-wire buttons named Close / Back / Cancel
            Transform searchRoot = craftPanel != null ? craftPanel.transform : transform;
            Button[] allBtns = searchRoot.GetComponentsInChildren<Button>(true);
            foreach (Button btn in allBtns)
            {
                if (btn == prevPageButton || btn == nextPageButton || btn == buildingTabButton ||
                    btn == utilityTabButton || btn == defenseTabButton || btn == weaponsTabButton ||
                    btn == consumablesTabButton || btn == toolsTabButton || btn == specialTabButton ||
                    btn == artifactTabButton) continue;

                string btnName = btn.gameObject.name.ToLowerInvariant();
                TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>(true);
                string textContent = btnText != null ? btnText.text.ToLowerInvariant() : "";

                if (btnName == "close" || btnName == "back" || btnName.Contains("closebtn") || btnName.Contains("backbtn") ||
                    textContent == "back" || textContent == "close" || textContent == "x")
                {
                    btn.onClick.RemoveListener(CloseCraftMenu);
                    btn.onClick.AddListener(CloseCraftMenu);
                }
            }

            if (searchInputField != null)
            {
                searchInputField.onValueChanged.AddListener(OnSearchValueChanged);
            }
        }

        /// <summary>
        /// สแกนหา CraftThumbnail จาก thumbnailSlots หรือจากลูกใน thumbnailContainer / Hierarchy
        /// </summary>
        [ContextMenu("Scan Existing Thumbnails")]
        public void ScanExistingThumbnails()
        {
            if (thumbnailSlots == null)
            {
                thumbnailSlots = new List<CraftThumbnail>();
            }

            // ถ้าใน Inspector ยังไม่ได้ลากใส่ ให้ดึงจากลูกของ thumbnailContainer หรือ GetComponentsInChildren อัตโนมัติ
            if (thumbnailSlots.Count == 0)
            {
                if (thumbnailContainer != null)
                {
                    foreach (Transform child in thumbnailContainer)
                    {
                        CraftThumbnail thumb = child.GetComponent<CraftThumbnail>();
                        if (thumb == null)
                        {
                            thumb = child.GetComponentInChildren<CraftThumbnail>(true);
                        }

                        if (thumb != null && !thumbnailSlots.Contains(thumb))
                        {
                            thumbnailSlots.Add(thumb);
                        }
                    }
                }
                else
                {
                    CraftThumbnail[] found = GetComponentsInChildren<CraftThumbnail>(true);
                    foreach (CraftThumbnail thumb in found)
                    {
                        if (thumb != null && !thumbnailSlots.Contains(thumb))
                        {
                            thumbnailSlots.Add(thumb);
                        }
                    }
                }
            }

            for (int i = 0; i < thumbnailSlots.Count; i++)
            {
                CraftThumbnail thumb = thumbnailSlots[i];
                if (thumb != null)
                {
                    thumb.AutoBindIfNeeded();
                    thumb.gameObject.SetActive(false);
                }
            }
        }

        private void FindPlayerInventory()
        {
            if (_playerInventory != null) return;

            PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (localPlayer != null && !localPlayer.IsRemotePlayer)
            {
                _playerInventory = localPlayer.GetComponent<PlayerInventory>();
            }

            if (_playerInventory == null)
            {
                _playerInventory = PlayerInventory.Instance ?? FindAnyObjectByType<PlayerInventory>();
            }

            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged -= HandleInventoryChanged;
                _playerInventory.OnInventoryChanged += HandleInventoryChanged;
            }
        }

        private void HandleInventoryChanged()
        {
            if (_isOpen)
            {
                if (_currentCategory == CraftingCategory.Artifact)
                {
                    RebuildFilteredList();
                    RefreshUI();
                }
                else
                {
                    RefreshActiveThumbnailsState();
                }
            }
        }

        // =====================================================
        //  Public API (เปิด / ปิด / เปลี่ยนหมวดหมู่ / ค้นหา)
        // =====================================================

        public void ToggleCraftMenu()
        {
            if (_isOpen)
                CloseCraftMenu();
            else
                OpenCraftMenu();
        }

        public void OpenCraftMenu(bool fromWorkbench = false)
        {
            _isOpenedFromWorkbench = fromWorkbench || WorkbenchBuilding.IsPlayerNearWorkbench;
            _lastAtWorkbench = IsAtWorkbench;
            FindPlayerInventory();
            if (craftingDatabase == null)
            {
                craftingDatabase = CraftingDatabase.Instance;
            }

            if (thumbnailSlots == null || thumbnailSlots.Count == 0)
            {
                ScanExistingThumbnails();
            }

            _isOpen = true;
            TutorialManager.NotifyEvent("PlayerOpenedCrafting");
            if (craftPanel != null)
            {
                craftPanel.SetActive(true);
            }

            UpdateWorkbenchCategoryTabsVisibility();

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Push(this);
            }

            _filteredRecipes.Clear();
            SelectCategory(_currentCategory);
        }

        public void CloseCraftMenu()
        {
            _isOpen = false;
            _isOpenedFromWorkbench = false;
            if (craftPanel != null)
            {
                craftPanel.SetActive(false);
            }

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Remove(this);
            }
        }

        public void ClosePopUp()
        {
            if (_isOpen)
            {
                CloseCraftMenu();
            }
        }

        // Aliases สำหรับลากใส่ Button OnClick ใน Inspector ได้ทันที
        public void OpenBuilding() => OpenCraftMenu();
        public void CloseBuilding() => CloseCraftMenu();
        public void ToggleBuilding() => ToggleCraftMenu();
        public void OnBackButtonClicked() => CloseCraftMenu();
        public void Close() => CloseCraftMenu();
        public void Open() => OpenCraftMenu();

        public void SelectCategory(CraftingCategory category)
        {
            if (!IsAtWorkbench && (category == CraftingCategory.Building || category == CraftingCategory.Defense))
            {
                category = CraftingCategory.Utility;
            }

            if (_isOpen && _currentCategory == category && string.IsNullOrEmpty(_currentSearchQuery) && _filteredRecipes.Count > 0)
            {
                UpdateWorkbenchCategoryTabsVisibility();
                UpdateCategoryTabButtons();
                return;
            }

            _currentCategory = category;
            _currentPage = 0;
            _selectedRecipe = null;
            _selectedThumbnail = null;
            UpdateWorkbenchCategoryTabsVisibility();
            UpdateCategoryTabButtons();
            RebuildFilteredList();
            RefreshUI();
        }

        /// <summary>
        /// เลือกแถวคราฟต์ที่ต้องการ: เปิดกรอบ Selected และส่งข้อมูลสูตรคราฟต์ไปยัง Description Panel ฝั่งขวา
        /// </summary>
        public void SelectRecipe(CraftThumbnail thumbnail, CraftingRecipe recipe)
        {
            _selectedRecipe = recipe;
            _selectedThumbnail = thumbnail;

            if (thumbnailSlots != null)
            {
                for (int i = 0; i < thumbnailSlots.Count; i++)
                {
                    CraftThumbnail slot = thumbnailSlots[i];
                    if (slot != null)
                    {
                        bool isSelected = (slot == thumbnail) || (slot.CurrentRecipe != null && recipe != null && slot.CurrentRecipe == recipe);
                        slot.SetSelected(isSelected);
                    }
                }
            }

            if (descriptionPanel != null)
            {
                descriptionPanel.DisplayRecipe(recipe);
            }
        }

        private void HandleThumbnailSelected(CraftThumbnail thumbnail, CraftingRecipe recipe)
        {
            SelectRecipe(thumbnail, recipe);
        }

        // เมธอดเสริมเผื่อลากใส่ OnClick() ของปุ่มใน Inspector โดยตรง
        public void SelectCategoryByIndex(int categoryIndex)
        {
            if (Enum.IsDefined(typeof(CraftingCategory), categoryIndex))
            {
                SelectCategory((CraftingCategory)categoryIndex);
            }
        }

        public void SelectBuildingTab() => SelectCategory(CraftingCategory.Building);
        public void SelectUtilityTab() => SelectCategory(CraftingCategory.Utility);
        public void SelectDefenseTab() => SelectCategory(CraftingCategory.Defense);
        public void SelectWeaponsTab() => SelectCategory(CraftingCategory.Weapons);
        public void SelectConsumablesTab() => SelectCategory(CraftingCategory.Consumables);
        public void SelectToolsTab() => SelectCategory(CraftingCategory.Tools);
        public void SelectSpecialTab() => SelectCategory(CraftingCategory.Special);
        public void SelectArtifactTab() => SelectCategory(CraftingCategory.Artifact);

        /// <summary>
        /// รีเฟรชรายการสูตรคราฟต์จาก CraftingDatabase ทันที (เช่น เมื่อเปิด/ปิด Cheat Unlock Legendary Artifact Craft)
        /// </summary>
        public void RefreshRecipesFromDatabase()
        {
            _currentPage = 0;
            _selectedRecipe = null;
            _selectedThumbnail = null;
            RebuildFilteredList();
            if (_isOpen)
            {
                RefreshUI();
            }
        }

        public void OnSearchValueChanged(string searchText)
        {
            _currentSearchQuery = searchText ?? string.Empty;
            _currentPage = 0;
            _selectedRecipe = null;
            _selectedThumbnail = null;
            RebuildFilteredList();
            RefreshUI();
        }

        public void NextPage()
        {
            if (_currentPage < _totalPages - 1)
            {
                _currentPage++;
                RefreshUI();
            }
        }

        public void PrevPage()
        {
            if (_currentPage > 0)
            {
                _currentPage--;
                RefreshUI();
            }
        }

        // =====================================================
        //  UI Refresh & Pagination
        // =====================================================

        /// <summary>
        /// ซ่อน/เปิดปุ่มหมวดหมู่เมนูฝั่งซ้าย (Building และ Defense) ตามสถานะว่าผู้เล่นอยู่ใกล้โต๊ะคราฟต์หรือไม่
        /// </summary>
        private void UpdateWorkbenchCategoryTabsVisibility()
        {
            bool atBench = IsAtWorkbench;

            if (buildingTabButton != null)
            {
                buildingTabButton.gameObject.SetActive(atBench);
            }
            if (defenseTabButton != null)
            {
                defenseTabButton.gameObject.SetActive(atBench);
            }

            // หากไม่ได้อยู่ที่โต๊ะคราฟต์ แล้วหมวดปัจจุบันยังค้างอยู่ที่ Building หรือ Defense ให้สลับไป Utility อัตโนมัติ
            if (!atBench && (_currentCategory == CraftingCategory.Building || _currentCategory == CraftingCategory.Defense))
            {
                _currentCategory = CraftingCategory.Utility;
                _currentPage = 0;
                _selectedRecipe = null;
                _selectedThumbnail = null;
            }

            if (buildingTabButton != null && buildingTabButton.transform.parent is RectTransform parentRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
            }
        }

        private void UpdateCategoryTabButtons()
        {
            UpdateWorkbenchCategoryTabsVisibility();
            UpdateTabVisual(buildingTabButton, _currentCategory == CraftingCategory.Building);
            UpdateTabVisual(utilityTabButton, _currentCategory == CraftingCategory.Utility);
            UpdateTabVisual(defenseTabButton, _currentCategory == CraftingCategory.Defense);
            UpdateTabVisual(weaponsTabButton, _currentCategory == CraftingCategory.Weapons);
            UpdateTabVisual(consumablesTabButton, _currentCategory == CraftingCategory.Consumables);
            UpdateTabVisual(toolsTabButton, _currentCategory == CraftingCategory.Tools);
            UpdateTabVisual(specialTabButton, _currentCategory == CraftingCategory.Special);
            UpdateTabVisual(artifactTabButton, _currentCategory == CraftingCategory.Artifact);
        }

        private void UpdateTabVisual(Button tabButton, bool isSelected)
        {
            if (tabButton == null) return;

            // คง interactable ไว้เสมอเพื่อไม่ให้โดน disabled gray-out ทับสี
            tabButton.interactable = true;

            // 1. ดึง Image จากตัว Button (GetComponent หรือ button.image) เพื่อสลับ Sprite
            Image targetImg = tabButton.GetComponent<Image>();
            if (targetImg == null)
            {
                targetImg = tabButton.image;
            }
            if (targetImg == null)
            {
                targetImg = tabButton.GetComponentInChildren<Image>();
            }

            if (targetImg != null)
            {
                if (isSelected && selectedTabSprite != null)
                {
                    targetImg.sprite = selectedTabSprite;
                }
                else if (!isSelected && unselectedTabSprite != null)
                {
                    targetImg.sprite = unselectedTabSprite;
                }
            }

            // 2. ดึง TextMeshPro จากลูก (GetComponentInChildren) เพื่อเปลี่ยนสีตัวหนังสือ (เลือก = สีดำ, ไม่ได้เลือก = สีขาว)
            TMP_Text label = tabButton.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.color = isSelected ? selectedTabTextColor : unselectedTabTextColor;
            }
        }

        private HashSet<string> CollectOwnedWeaponNames()
        {
            var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            FindPlayerInventory();
            if (_playerInventory == null || _playerInventory.Slots == null) return owned;

            for (int i = 0; i < _playerInventory.Slots.Count; i++)
            {
                InventorySlot slot = _playerInventory.Slots[i];
                if (slot == null || slot.quantity <= 0 || string.IsNullOrWhiteSpace(slot.itemName)) continue;
                if (WeaponArtifactManager.IsWeaponItem(slot.itemName))
                {
                    owned.Add(slot.itemName.Trim());
                }
            }
            return owned;
        }

        private void RebuildFilteredList()
        {
            _filteredRecipes.Clear();
            if (craftingDatabase == null)
            {
                craftingDatabase = CraftingDatabase.Instance;
            }
            if (craftingDatabase == null) return;

            bool hasSearchQuery = !string.IsNullOrWhiteSpace(_currentSearchQuery);
            CraftingCategory? filterCat = hasSearchQuery ? (CraftingCategory?)null : _currentCategory;
            List<CraftingRecipe> matched = craftingDatabase.SearchRecipes(_currentSearchQuery, filterCat);

            bool atBench = IsAtWorkbench;
            bool needOwnedWeaponFilter = !CraftingDatabase.UnlockLegendaryArtifactCraft;
            HashSet<string> ownedWeapons = null;

            for (int i = 0; i < matched.Count; i++)
            {
                CraftingRecipe rec = matched[i];
                if (rec == null) continue;

                // While searching globally across tabs, still hide Building/Defense if player is not at a Workbench
                if (!atBench && (rec.category == CraftingCategory.Building || rec.category == CraftingCategory.Defense))
                {
                    continue;
                }

                // Filter Artifact recipes to weapons the player currently owns (unless Cheat is active)
                if (rec.category == CraftingCategory.Artifact && needOwnedWeaponFilter)
                {
                    if (ownedWeapons == null) ownedWeapons = CollectOwnedWeaponNames();
                    if (ownedWeapons.Count == 0) continue;

                    string artName = rec.ResolvedResultName;
                    bool usable = false;
                    foreach (string wep in ownedWeapons)
                    {
                        if (WeaponArtifactManager.IsArtifactCompatibleWithWeapon(artName, wep))
                        {
                            usable = true;
                            break;
                        }
                    }
                    if (!usable) continue;
                }

                _filteredRecipes.Add(rec);
            }
        }

        public void RefreshUI()
        {
            FindPlayerInventory();

            if (thumbnailSlots == null || thumbnailSlots.Count == 0)
            {
                ScanExistingThumbnails();
            }

            // ถ้ามี slot อยู่ใน List จะใช้จำนวน slot นั้นเป็นขนาดต่อหน้าทันที (เช่น 6 ช่องตาม UI)
            int pageSize = thumbnailSlots.Count > 0 ? thumbnailSlots.Count : Mathf.Max(1, itemsPerPage);
            int totalRecipes = _filteredRecipes.Count;
            _totalPages = Mathf.Max(1, Mathf.CeilToInt((float)totalRecipes / pageSize));
            _currentPage = Mathf.Clamp(_currentPage, 0, _totalPages - 1);

            // อัปเดตตัวเลขหน้าและปุ่ม < >
            if (pageNumberText != null)
            {
                pageNumberText.text = (_currentPage + 1).ToString();
            }
            if (prevPageButton != null)
            {
                prevPageButton.interactable = _currentPage > 0;
            }
            if (nextPageButton != null)
            {
                nextPageButton.interactable = _currentPage < _totalPages - 1;
            }

            int startIndex = _currentPage * pageSize;

            CraftThumbnail firstValidThumb = null;
            CraftingRecipe firstValidRecipe = null;
            bool currentSelectionFoundOnPage = false;

            // วนเซตข้อมูลลงในช่องที่มีอยู่เดิม ไม่สร้างใหม่ ไม่เปลือง Memory
            for (int i = 0; i < thumbnailSlots.Count; i++)
            {
                CraftThumbnail thumb = thumbnailSlots[i];
                if (thumb == null) continue;

                int recipeIndex = startIndex + i;
                if (recipeIndex < totalRecipes)
                {
                    CraftingRecipe recipe = _filteredRecipes[recipeIndex];
                    thumb.gameObject.SetActive(true);
                    thumb.SetData(recipe, _playerInventory, HandleThumbnailCraftClicked, HandleThumbnailSelected);

                    if (firstValidThumb == null)
                    {
                        firstValidThumb = thumb;
                        firstValidRecipe = recipe;
                    }

                    if (_selectedRecipe != null && recipe == _selectedRecipe)
                    {
                        currentSelectionFoundOnPage = true;
                        thumb.SetSelected(true);
                    }
                    else
                    {
                        thumb.SetSelected(false);
                    }
                }
                else
                {
                    thumb.Clear();
                    thumb.gameObject.SetActive(false);
                }
            }

            // จัดการพาเนลรายละเอียด: ถ้ายังไม่ได้เลือก หรือไอเทมเดิมไม่ได้อยู่ในหน้านี้ ให้เลือกไอเทมแรกของหน้าเป็นค่าเริ่มต้น
            if (!currentSelectionFoundOnPage && firstValidRecipe != null)
            {
                SelectRecipe(firstValidThumb, firstValidRecipe);
            }
            else if (currentSelectionFoundOnPage && _selectedRecipe != null)
            {
                if (descriptionPanel != null)
                {
                    descriptionPanel.DisplayRecipe(_selectedRecipe);
                }
            }
            else if (firstValidRecipe == null)
            {
                if (descriptionPanel != null)
                {
                    descriptionPanel.Clear();
                }
            }
        }

        private void RefreshActiveThumbnailsState()
        {
            for (int i = 0; i < thumbnailSlots.Count; i++)
            {
                CraftThumbnail thumb = thumbnailSlots[i];
                if (thumb != null && thumb.gameObject.activeSelf && thumb.CurrentRecipe != null)
                {
                    thumb.RefreshState(_playerInventory);
                }
            }
        }

        // =====================================================
        //  Crafting Execution
        // =====================================================

        private void HandleThumbnailCraftClicked(CraftingRecipe recipe)
        {
            if (recipe == null) return;

            // ตรวจสอบเงื่อนไขโต๊ะคราฟต์: เฉพาะหมวด Building และ Defense เท่านั้นที่ต้องใช้โต๊ะคราฟต์
            if (RequiresWorkbench(recipe) && !IsAtWorkbench)
            {
                Debug.Log($"[CraftController] Cannot craft '{recipe.recipeName}': Requires Crafting Table (Workbench)!");
                return;
            }

            // ตรวจสอบว่าเป็นสิ่งปลูกสร้างหรือไม่ ถ้าใช่ ให้ปิดหน้าต่างคราฟต์แล้วเข้าสู่โหมดเล็งวาง (Build Mode) ทันที
            if (BuildingManager.Instance != null && BuildingPlacer.Instance != null)
            {
                BuildingData bData = BuildingManager.Instance.GetBuildingDataForRecipe(recipe);
                if (bData != null)
                {
                    FindPlayerInventory();
                    bool canBuild = FreeCraftMode || (craftingDatabase != null ? craftingDatabase.CanCraft(recipe, _playerInventory) : true);
                    if (!canBuild)
                    {
                        Debug.Log($"[CraftController] Not enough materials to build '{bData.buildingName}'!");
                        return;
                    }

                    CloseCraftMenu();
                    BuildingPlacer.Instance.StartPlacement(bData, recipe);
                    return;
                }
            }

            TryCraftRecipe(recipe);
        }

        /// <summary>
        /// ตรวจสอบว่ากระเป๋าผู้เล่นมีที่ว่างพอรับไอเทมผลลัพธ์จากสูตรคราฟต์นี้หรือไม่
        /// (จำลองการหักวัตถุดิบก่อนตามจริง เผื่อกรณีช่องวัตถุดิบหมดพอดีแล้วว่างให้ใส่ผลลัพธ์ได้
        /// ส่วนสิ่งปลูกสร้างและเงินจะไม่กินช่องกระเป๋า จึงคืนค่า true เสมอ)
        /// </summary>
        public static bool HasInventorySpaceForRecipe(CraftingRecipe recipe, PlayerInventory inventory, bool isFreeCraft = false)
        {
            if (recipe == null || inventory == null) return false;

            // สิ่งปลูกสร้างจะเข้าสู่โหมดวาง (Build Mode) ไม่ได้เข้ากระเป๋า
            if (BuildingManager.Instance != null && BuildingManager.Instance.GetBuildingDataForRecipe(recipe) != null)
            {
                return true;
            }

            // เงินเข้ากระเป๋าตังค์ ไม่กินช่องกระเป๋า
            if (recipe.resultItem != null && recipe.resultItem.type == ItemType.Money)
            {
                return true;
            }

            string rawResultName = recipe.ResolvedResultName;
            int resultAmount = Mathf.Max(1, recipe.resultAmount);
            if (string.IsNullOrEmpty(rawResultName)) return false;

            string resolvedResult = inventory.ResolveItemName(rawResultName);
            int maxStack = PlayerInventory.GetMaxStackSize(resolvedResult);

            // คัดลอกช่องกระเป๋าปัจจุบันเพื่อจำลอง (ไม่แก้ไขข้อมูลจริง)
            var simSlots = new List<(string cleanName, int qty)>();
            if (inventory.Slots != null)
            {
                for (int i = 0; i < inventory.Slots.Count; i++)
                {
                    InventorySlot s = inventory.Slots[i];
                    if (s != null && !string.IsNullOrEmpty(s.itemName) && s.quantity > 0)
                    {
                        simSlots.Add((s.itemName.Trim().ToLowerInvariant(), s.quantity));
                    }
                }
            }

            // จำลองการหักวัตถุดิบก่อน (ถ้าไม่ใช่โหมด Free Craft)
            if (!isFreeCraft && recipe.ingredients != null)
            {
                for (int i = 0; i < recipe.ingredients.Count; i++)
                {
                    CraftingIngredient ing = recipe.ingredients[i];
                    string reqName = ing.ResolvedItemName;
                    int needed = ing.amount;
                    if (string.IsNullOrEmpty(reqName) || needed <= 0) continue;

                    string cleanReq = reqName.Trim().ToLowerInvariant();
                    for (int s = simSlots.Count - 1; s >= 0 && needed > 0; s--)
                    {
                        if (simSlots[s].cleanName == cleanReq)
                        {
                            int take = Mathf.Min(simSlots[s].qty, needed);
                            int rem = simSlots[s].qty - take;
                            needed -= take;
                            if (rem <= 0) simSlots.RemoveAt(s);
                            else simSlots[s] = (simSlots[s].cleanName, rem);
                        }
                    }
                }
            }

            // ตรวจสอบว่าจะใส่ผลลัพธ์ลงช่องที่เหลือได้หรือไม่
            int remainingToAdd = resultAmount;
            if (maxStack > 1)
            {
                string cleanResult = resolvedResult.Trim().ToLowerInvariant();
                for (int i = 0; i < simSlots.Count && remainingToAdd > 0; i++)
                {
                    if (simSlots[i].cleanName == cleanResult)
                    {
                        int space = maxStack - simSlots[i].qty;
                        if (space > 0)
                        {
                            remainingToAdd -= Mathf.Min(space, remainingToAdd);
                        }
                    }
                }
            }

            if (remainingToAdd <= 0) return true;

            int newSlotsNeeded = Mathf.CeilToInt((float)remainingToAdd / Mathf.Max(1, maxStack));
            return (simSlots.Count + newSlotsNeeded) <= inventory.MaxSlots;
        }

        /// <summary>
        /// ทำการคราฟต์ไอเทมตามสูตร: ตรวจสอบวัตถุดิบ + พื้นที่กระเป๋า -> หักวัตถุดิบออกจากกระเป๋า -> เพิ่มไอเทมผลลัพธ์
        /// </summary>
        public bool TryCraftRecipe(CraftingRecipe recipe)
        {
            if (recipe == null) return false;
            FindPlayerInventory();

            if (_playerInventory == null)
            {
                Debug.LogWarning("[CraftController] Cannot craft: PlayerInventory not found!");
                return false;
            }

            if (craftingDatabase == null)
            {
                craftingDatabase = CraftingDatabase.Instance;
            }

            bool isFree = FreeCraftMode;

            // 1. ตรวจสอบว่ามีวัตถุดิบครบทุกชิ้นหรือไม่ (ถ้าไม่ใช่โหมด Free Craft)
            if (!isFree)
            {
                if (recipe.ingredients == null || recipe.ingredients.Count == 0) return false;
                for (int i = 0; i < recipe.ingredients.Count; i++)
                {
                    CraftingIngredient ing = recipe.ingredients[i];
                    string reqName = ing.ResolvedItemName;
                    if (string.IsNullOrEmpty(reqName) || _playerInventory.GetItemCount(reqName) < ing.amount)
                    {
                        Debug.Log($"[CraftController] Not enough '{reqName}' to craft '{recipe.recipeName}'.");
                        return false;
                    }
                }
            }

            // 1.5 ตรวจสอบว่ากระเป๋ามีที่ว่างพอสำหรับรับไอเทมผลลัพธ์หรือไม่ (ห้ามคราฟต์ถ้ากระเป๋าเต็ม!)
            if (!HasInventorySpaceForRecipe(recipe, _playerInventory, isFree))
            {
                Debug.LogWarning($"[CraftController] Cannot craft '{recipe.recipeName}': Inventory is full ({_playerInventory.UsedSlots}/{_playerInventory.MaxSlots})!");
                PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
                if (localPlayer != null && DamageNumberManager.Instance != null)
                {
                    DamageNumberManager.Instance.SpawnDamageNumber(
                        localPlayer.transform.position + Vector3.up * 2.0f,
                        0f,
                        false,
                        "INVENTORY FULL!"
                    );
                }
                RefreshActiveThumbnailsState();
                return false;
            }

            // 2. หักวัตถุดิบทั้งหมดออกจาก PlayerInventory (ถ้าไม่ใช่โหมด Free Craft)
            var deductedIngredients = new List<(string itemName, int amount)>();
            if (!isFree && recipe.ingredients != null)
            {
                for (int i = 0; i < recipe.ingredients.Count; i++)
                {
                    CraftingIngredient ing = recipe.ingredients[i];
                    string reqName = ing.ResolvedItemName;
                    if (_playerInventory.RemoveItem(reqName, ing.amount))
                    {
                        deductedIngredients.Add((reqName, ing.amount));
                    }
                }
            }

            // 3. มอบไอเทมผลลัพธ์เข้า PlayerInventory
            string resultName = recipe.ResolvedResultName;
            int resultAmount = Mathf.Max(1, recipe.resultAmount);
            bool craftAdded = false;
            string actualAwardedName = resultName;

            bool isMysteryArtifactCraft = TryGetRandomArtifactCraftRarity(resultName, out ArtifactRarity craftedArtifactRarity);
            if (isMysteryArtifactCraft)
            {
                ItemData rolledArt = WeaponArtifactManager.RollRandomArtifactByRarity(craftedArtifactRarity);
                if (rolledArt != null && !string.IsNullOrEmpty(rolledArt.itemName))
                {
                    actualAwardedName = rolledArt.itemName;
                    resultAmount = 1;
                }
            }

            bool prevSuppress = _playerInventory.SuppressNotificationEvents;
            _playerInventory.SuppressNotificationEvents = !isMysteryArtifactCraft;
            try
            {
                if (recipe.resultItem != null && recipe.resultItem.type == ItemType.Money)
                {
                    _playerInventory.AddMoney(resultAmount);
                    craftAdded = true;
                }
                else
                {
                    craftAdded = _playerInventory.AddItem(actualAwardedName, resultAmount);
                }

                // Safety rollback: หาก AddItem ล้มเหลวให้คืนวัตถุดิบที่หักไปแล้วทั้งหมด
                if (!craftAdded && deductedIngredients.Count > 0)
                {
                    _playerInventory.SuppressNotificationEvents = true;
                    for (int i = 0; i < deductedIngredients.Count; i++)
                    {
                        _playerInventory.AddItem(deductedIngredients[i].itemName, deductedIngredients[i].amount);
                    }
                }
            }
            finally
            {
                _playerInventory.SuppressNotificationEvents = prevSuppress;
            }

            if (!craftAdded)
            {
                Debug.LogWarning($"[CraftController] Rolled back craft '{recipe.recipeName}' because result could not be added to inventory.");
                RefreshActiveThumbnailsState();
                return false;
            }

            if (isMysteryArtifactCraft)
            {
                PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
                if (localPlayer != null && DamageNumberManager.Instance != null)
                {
                    DamageNumberManager.Instance.SpawnDamageNumber(
                        localPlayer.transform.position + Vector3.up * 2.1f,
                        0f,
                        craftedArtifactRarity != ArtifactRarity.Common,
                        $"[{craftedArtifactRarity}] {actualAwardedName}!"
                    );
                }
            }

            if (isFree)
            {
                Debug.Log($"[CraftController] [FreeCraft] Crafted '{actualAwardedName}' x{resultAmount} (ฟรี ไม่เสียวัตถุดิบ)!");
            }
            else
            {
                Debug.Log($"[CraftController] Crafted '{actualAwardedName}' x{resultAmount}!");
            }
            OnRecipeCrafted?.Invoke(recipe);
            GameAudioManager.Instance?.PlayCraftComplete();

            // 4. รีเฟรชสถานะปุ่มและจำนวนของทันที
            RefreshActiveThumbnailsState();
            if (descriptionPanel != null && descriptionPanel.CurrentRecipe != null)
            {
                descriptionPanel.DisplayRecipe(descriptionPanel.CurrentRecipe);
            }
            return true;
        }

        private static bool TryGetRandomArtifactCraftRarity(string resultName, out ArtifactRarity rarity)
        {
            rarity = ArtifactRarity.Common;
            if (string.IsNullOrWhiteSpace(resultName)) return false;
            string clean = resultName.Trim().ToLowerInvariant();
            if (clean == "random common artifact" || clean == "common artifact")
            {
                rarity = ArtifactRarity.Common;
                return true;
            }
            if (clean == "random rare artifact" || clean == "rare artifact")
            {
                rarity = ArtifactRarity.Rare;
                return true;
            }
            return false;
        }
    }
}

