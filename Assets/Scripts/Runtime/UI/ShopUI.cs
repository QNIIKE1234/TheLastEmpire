using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TheLastEmpire
{
    /// <summary>
    /// ข้อมูลสินค้าในร้าน — กำหนดผ่าน Inspector ของ ShopUI
    /// </summary>
    [Serializable]
    public class ShopItem
    {
        [Tooltip("ชื่อไอเทม ต้องตรงกับชื่อที่ใช้ใน PlayerInventory.AddItem()")]
        public string itemName;
        [Tooltip("ราคา (หน่วยเดียวกับ PlayerInventory.Money)")]
        public int price;
        [Tooltip("จำนวนสต็อก (-1 = ไม่จำกัด)")]
        public int stock = -1;
        [Tooltip("Icon แสดงใน Slot (optional)")]
        public Sprite icon;
    }

    /// <summary>
    /// ShopUI — จัดการหน้าร้านค้า ซื้อ/ขาย
    /// ใช้ Pattern เดียวกับ CraftController:
    /// - อ้างอิงแถว InventoryItemSlot เดิมที่มีอยู่แล้วใน UI (itemSlots)
    /// - วน SetData ซ้ำ ไม่ Instantiate ใหม่ ไม่สร้างขยะใน Memory
    /// - ระบบ Pagination อิงตามจำนวน Slots ในหน้าอัตโนมัติ
    /// </summary>
    public class ShopUI : MonoBehaviour, IPopUp
    {
        public static ShopUI Instance { get; private set; }

        // =====================================================
        //  Inspector Fields
        // =====================================================

        [Header("UI References")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text walletText;
        [SerializeField] private TMP_Text shopTitleText;
        [Tooltip("Image แสดงรูป NPC เจ้าของร้าน (หากไม่ลากใส่ ระบบจะหา Child ชื่อ 'NPC' ใน shopPanel ให้อัตโนมัติ)")]
        [SerializeField] private Image npcPortraitImage;
        [Tooltip("Content GO ที่มี InventoryItemSlot ลูก (Optional: หากไม่ลาก itemSlots ระบบจะดึงลูกจาก Container นี้ให้อัตโนมัติ)")]
        [SerializeField] private GameObject itemSlotsContainer;

        [Header("Item Slots (รายการแถวสินค้า)")]
        [Tooltip("ลากแถว InventoryItemSlot ทั้งหมดที่วางอยู่ในหน้าต่าง UI ใส่ที่นี่ (เช่น 7-8 แถว) เพื่อวนเซตข้อมูลซ้ำ ไม่สร้างใหม่")]
        [SerializeField] private List<InventoryItemSlot> itemSlots = new List<InventoryItemSlot>();

        [Header("Pagination")]
        [Tooltip("จำนวนแถวต่อ 1 หน้า (ถ้าลาก itemSlots ไว้จะอิงตามจำนวนช่องใน List อัตโนมัติ)")]
        [SerializeField] private int slotsPerPage = 7;
        [SerializeField] private Button prevPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private TMP_Text pageIndicatorText;

        [Header("Tab Navigation")]
        [SerializeField] private Button tabBuyButton;
        [SerializeField] private Button tabSellButton;

        [Header("Shop Stock")]
        [Tooltip("รายการสินค้าในร้านนี้ (เผื่ออยากตั้ง default ไว้)")]
        [SerializeField] private System.Collections.Generic.List<ShopItemConfig> shopItems = new System.Collections.Generic.List<ShopItemConfig>();
        private bool _isFree = false;

        /// <summary>
        /// Global Free Shop toggle controlled from the [F1] Cheat Menu.
        /// When true, every NPC shop sells all items for $0 immediately.
        /// </summary>
        public static bool GlobalFreeShop { get; private set; } = false;

        public bool IsEffectiveFree => _isFree || GlobalFreeShop;

        public static void SetGlobalFreeShop(bool enabled)
        {
            GlobalFreeShop = enabled;
            if (Instance != null && Instance.IsOpen)
            {
                Instance._currentPage = 0;
                Instance.RefreshUI();
            }
        }

        private readonly List<ShopItemConfig> _effectiveBuyItemsCache = new List<ShopItemConfig>();

        /// <summary>
        /// คืนรายการสินค้าสำหรับแท็บ Buy:
        /// - โหมดปกติ: แสดงสินค้าของ NPC ร้านนั้นตามปกติ
        /// - โหมด Free Shop (_isFree หรือ GlobalFreeShop): ปลดล็อกอาวุธทุกชิ้นในเกม (ปืน + อาวุธประชิด + ระเบิด)
        ///   และกระสุนจริงทุกชนิดขึ้นหน้าแรกให้ซื้อฟรี $0 พร้อมสินค้าเดิมของร้านทั้งหมดแบบไม่ซ้ำ
        /// </summary>
        public const string BackpackExpansionItemName = "Backpack Expansion";
        public const int BackpackExpansionSlotBonus = 7;
        public const int BackpackExpansionDefaultPrice = 1500;

        public static bool IsBackpackExpansionItem(ItemData data)
        {
            if (data == null) return false;
            if (string.Equals(data.itemName, BackpackExpansionItemName, StringComparison.OrdinalIgnoreCase))
                return true;
            return !string.IsNullOrEmpty(data.name) &&
                   data.name.IndexOf("BackpackExpansion", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private List<ShopItemConfig> GetEffectiveBuyItems()
        {
            if (!IsEffectiveFree)
            {
                return shopItems;
            }

            _effectiveBuyItemsCache.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (ItemDatabase.Instance != null && ItemDatabase.Instance.allItems != null)
            {
                var weapons = new List<ItemData>();
                var ammos = new List<ItemData>();

                for (int i = 0; i < ItemDatabase.Instance.allItems.Count; i++)
                {
                    ItemData data = ItemDatabase.Instance.allItems[i];
                    if (data == null || string.IsNullOrWhiteSpace(data.itemName)) continue;

                    if (data.type == ItemType.RangedWeapon ||
                        data.type == ItemType.MeleeWeapon ||
                        data.type == ItemType.ThrowingWeapon)
                    {
                        weapons.Add(data);
                    }
                    else if (data.type == ItemType.Ammo &&
                             !data.itemName.Trim().Equals("Ammo", StringComparison.OrdinalIgnoreCase))
                    {
                        ammos.Add(data);
                    }
                }

                // วางกระสุนจริงทุกชนิดขึ้นหน้าแรกก่อน แล้วตามด้วยอาวุธทุกชิ้น (จะได้เห็นทั้งกระสุนและอาวุธทันที)
                ammos.Sort((a, b) => string.Compare(a.itemName, b.itemName, StringComparison.OrdinalIgnoreCase));
                for (int i = 0; i < ammos.Count; i++)
                {
                    if (seen.Add(ammos[i].itemName.Trim()))
                    {
                        _effectiveBuyItemsCache.Add(new ShopItemConfig { item = ammos[i], price = 0 });
                    }
                }

                weapons.Sort((a, b) =>
                {
                    int tCmp = ((int)a.type).CompareTo((int)b.type);
                    if (tCmp != 0) return tCmp;
                    return string.Compare(a.itemName, b.itemName, StringComparison.OrdinalIgnoreCase);
                });

                for (int i = 0; i < weapons.Count; i++)
                {
                    if (seen.Add(weapons[i].itemName.Trim()))
                    {
                        _effectiveBuyItemsCache.Add(new ShopItemConfig { item = weapons[i], price = 0 });
                    }
                }
            }

            if (shopItems != null)
            {
                for (int i = 0; i < shopItems.Count; i++)
                {
                    ShopItemConfig cfg = shopItems[i];
                    if (cfg.item == null || string.IsNullOrWhiteSpace(cfg.item.itemName)) continue;
                    if (seen.Add(cfg.item.itemName.Trim()))
                    {
                        _effectiveBuyItemsCache.Add(cfg);
                    }
                }
            }

            return _effectiveBuyItemsCache;
        }

        // =====================================================
        //  Internal State
        // =====================================================

        private int _currentPage = 0;
        private int _totalPages  = 1;

        public enum ShopMode { Buy, Sell }
        private ShopMode _currentMode = ShopMode.Buy;

        private PlayerInventory _playerInventory;
        private bool _isOpen = false;
        private Sprite _defaultNpcPortraitSprite;

        public bool IsOpen => _isOpen;

        // =====================================================
        //  Unity Lifecycle
        // =====================================================

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);

                ScanExistingSlots();
                ResolveNpcPortraitImage();

                if (pageIndicatorText != null) pageIndicatorText.raycastTarget = false;
                if (prevPageButton != null) { prevPageButton.onClick.AddListener(PrevPage); prevPageButton.transform.SetAsLastSibling(); }
                if (nextPageButton != null) { nextPageButton.onClick.AddListener(NextPage); nextPageButton.transform.SetAsLastSibling(); }
                
                if (tabBuyButton != null) tabBuyButton.onClick.AddListener(() => SwitchTab(ShopMode.Buy));
                if (tabSellButton != null) tabSellButton.onClick.AddListener(() => SwitchTab(ShopMode.Sell));

                // Close button setup
                if (closeButton == null && shopPanel != null)
                {
                    Button[] btns = shopPanel.GetComponentsInChildren<Button>(true);
                    foreach (var b in btns)
                    {
                        if (b.name.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            b.name.IndexOf("exit", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            closeButton = b;
                            break;
                        }
                    }
                }
                if (closeButton != null)
                {
                    closeButton.onClick.AddListener(CloseShop);
                }

                if (shopPanel != null)
                {
                    shopPanel.SetActive(false);
                }
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Start() => FindInventory();

        private void Update()
        {
            if (!_isOpen) return;

            // Co-op Safety: auto-close Shop if local player gets downed while shopping online
            PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (localPlayer != null && !localPlayer.IsRemotePlayer && localPlayer.IsDowned)
            {
                CloseShop();
            }
        }

        private void OnDestroy()
        {
            if (_playerInventory != null)
                _playerInventory.OnMoneyChanged -= OnWalletChanged;
        }

        // =====================================================
        //  Slots Setup (Same as CraftController)
        // =====================================================

        public void ScanExistingSlots()
        {
            if (itemSlots == null)
            {
                itemSlots = new List<InventoryItemSlot>();
            }

            // ถ้าใน Inspector ยังไม่ได้ลากใส่ ให้ดึงจากลูกของ itemSlotsContainer อัตโนมัติ
            if (itemSlots.Count == 0 && itemSlotsContainer != null)
            {
                foreach (Transform child in itemSlotsContainer.transform)
                {
                    InventoryItemSlot slot = child.GetComponent<InventoryItemSlot>();
                    if (slot == null) slot = child.GetComponentInChildren<InventoryItemSlot>(true);
                    if (slot != null && !itemSlots.Contains(slot))
                    {
                        itemSlots.Add(slot);
                    }
                }
            }
        }

        private void ResolveNpcPortraitImage()
        {
            if (npcPortraitImage == null && shopPanel != null)
            {
                Transform npcTr = shopPanel.transform.Find("NPC");
                if (npcTr == null)
                {
                    Image[] imgs = shopPanel.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        if (imgs[i] != null && string.Equals(imgs[i].name, "NPC", StringComparison.OrdinalIgnoreCase))
                        {
                            npcTr = imgs[i].transform;
                            break;
                        }
                    }
                }
                if (npcTr != null)
                {
                    npcPortraitImage = npcTr.GetComponent<Image>();
                }
            }

            if (npcPortraitImage != null && _defaultNpcPortraitSprite == null)
            {
                _defaultNpcPortraitSprite = npcPortraitImage.sprite;
            }
        }

        private void ApplyShopNpcVisual(Sprite npcSprite, string npcDisplayName)
        {
            ResolveNpcPortraitImage();
            if (npcPortraitImage != null)
            {
                Sprite targetSprite = npcSprite != null ? npcSprite : _defaultNpcPortraitSprite;
                if (targetSprite != null)
                {
                    npcPortraitImage.sprite = targetSprite;
                    npcPortraitImage.preserveAspect = true;
                    npcPortraitImage.color = Color.white;
                    npcPortraitImage.gameObject.SetActive(true);
                }
                else
                {
                    npcPortraitImage.gameObject.SetActive(false);
                }
            }

            if (shopTitleText != null && !string.IsNullOrWhiteSpace(npcDisplayName))
            {
                shopTitleText.text = npcDisplayName;
            }
        }

        // =====================================================
        //  Public API
        // =====================================================

        /// <summary>
        /// เปิดร้านค้า — เรียกจาก NPCController
        /// </summary>
        public void OpenShopMenu(
            System.Collections.Generic.List<ShopItemConfig> items = null,
            bool isFree = false,
            Sprite npcSprite = null,
            string npcDisplayName = null)
        {
            FindInventory();

            if (items != null)
            {
                shopItems = items;
                _isFree = isFree;
            }

            ApplyShopNpcVisual(npcSprite, npcDisplayName);
            ScanExistingSlots();

            _isOpen = true;
            SwitchTab(ShopMode.Buy);

            if (shopPanel != null) shopPanel.SetActive(true);

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (PopUpManager.Instance != null) PopUpManager.Instance.Push(this);
        }

        public void SwitchTab(ShopMode mode)
        {
            _currentMode = mode;
            _currentPage = 0;

            bool isBuy = mode == ShopMode.Buy;

            UpdateTabButton(tabBuyButton, isBuy);
            UpdateTabButton(tabSellButton, !isBuy);

            RefreshUI();
        }

        private void UpdateTabButton(Button btn, bool isSelected)
        {
            if (btn == null) return;
            btn.interactable = !isSelected;

            ColorBlock cb = btn.colors;
            // แท็บที่เลือกอยู่: ให้แสดงสว่างเต็ม 100%
            cb.disabledColor = new Color(1f, 1f, 1f, 1f);
            // แท็บที่ไม่ได้เลือก: ให้แสดงสีมืดลง/จางลง (60%)
            cb.normalColor = new Color(0.65f, 0.65f, 0.65f, 0.6f);
            cb.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 0.9f);
            btn.colors = cb;

            TMP_Text label = btn.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.color = isSelected ? Color.black : new Color(0.2f, 0.2f, 0.2f, 0.65f);
            }
        }

        /// <summary>
        /// ปิดร้านค้า
        /// </summary>
        public void CloseShop()
        {
            _isOpen = false;
            if (shopPanel != null) shopPanel.SetActive(false);

            if (PopUpManager.Instance != null) PopUpManager.Instance.Remove(this);
        }

        public void ClosePopUp()
        {
            if (_isOpen)
            {
                CloseShop();
            }
        }

        public void NextPage()
        {
            if (_currentPage < _totalPages - 1) { _currentPage++; RefreshUI(); }
        }

        public void PrevPage()
        {
            if (_currentPage > 0) { _currentPage--; RefreshUI(); }
        }

        // =====================================================
        //  Refresh UI
        // =====================================================

        public void RefreshUI()
        {
            if (itemSlots == null || itemSlots.Count == 0)
            {
                ScanExistingSlots();
            }

            if (itemSlots == null || itemSlots.Count == 0) return;

            if (walletText != null && _playerInventory != null)
                walletText.text = $"Wallet: <color=yellow>${_playerInventory.Money}</color>";

            int totalItems = 0;
            List<ShopItemConfig> activeBuyItems = null;
            List<KeyValuePair<string, int>> sellItems = null;

            if (_currentMode == ShopMode.Buy)
            {
                activeBuyItems = GetEffectiveBuyItems();
                totalItems = activeBuyItems != null ? activeBuyItems.Count : 0;
            }
            else
            {
                if (_playerInventory != null)
                {
                    sellItems = new List<KeyValuePair<string, int>>(_playerInventory.GetItemQuantities());
                    totalItems = sellItems.Count;
                }
            }

            // ถ้ามี slot อยู่ใน List จะใช้จำนวน slot นั้นเป็นขนาดต่อหน้าทันที (เช่น 7-8 ช่องตาม UI)
            int pageSize = itemSlots.Count > 0 ? itemSlots.Count : Mathf.Max(1, slotsPerPage);
            _totalPages  = Mathf.Max(1, Mathf.CeilToInt((float)totalItems / pageSize));
            _currentPage = Mathf.Clamp(_currentPage, 0, _totalPages - 1);

            bool multiPage = _totalPages > 1;
            if (pageIndicatorText != null)
            {
                pageIndicatorText.gameObject.SetActive(multiPage);
                if (multiPage) pageIndicatorText.text = $"{_currentPage + 1} / {_totalPages}";
            }
            if (prevPageButton != null)
            {
                prevPageButton.gameObject.SetActive(multiPage);
                prevPageButton.interactable = _currentPage > 0;
            }
            if (nextPageButton != null)
            {
                nextPageButton.gameObject.SetActive(multiPage);
                nextPageButton.interactable = _currentPage < _totalPages - 1;
            }

            int startIdx = _currentPage * pageSize;

            if (totalItems == 0)
            {
                // ถ้าไม่มีไอเทม ให้ช่องแรกแสดงข้อความว่าไม่มีของ และซ่อนช่องที่เหลือ
                for (int i = 0; i < itemSlots.Count; i++)
                {
                    if (itemSlots[i] == null) continue;
                    if (i == 0)
                    {
                        itemSlots[i].gameObject.SetActive(true);
                        itemSlots[i].SetData("- No Items -", 0, null, false, null);
                    }
                    else
                    {
                        itemSlots[i].gameObject.SetActive(false);
                    }
                }
                return;
            }

            // วนเซตข้อมูลลงในช่องที่มีอยู่เดิม ไม่ instantiate ใหม่ ไม่สร้างขยะใน memory (แบบเดียวกับ CraftController)
            for (int i = 0; i < itemSlots.Count; i++)
            {
                InventoryItemSlot slot = itemSlots[i];
                if (slot == null) continue;

                int itemIndex = startIdx + i;
                if (itemIndex < totalItems)
                {
                    slot.gameObject.SetActive(true);

                    if (_currentMode == ShopMode.Buy)
                    {
                        ShopItemConfig item = activeBuyItems[itemIndex];
                        if (item.item == null)
                        {
                            slot.gameObject.SetActive(false);
                            continue;
                        }

                        int displayPrice = IsEffectiveFree ? 0 : item.price;
                        bool isBagUpgrade = IsBackpackExpansionItem(item.item);
                        bool bagAtMax = isBagUpgrade && _playerInventory != null && !_playerInventory.CanExpandSlots;
                        bool canAfford = !bagAtMax && _playerInventory != null && _playerInventory.CanAfford(displayPrice);

                        string displayName;
                        if (isBagUpgrade)
                        {
                            int curMax = _playerInventory != null ? _playerInventory.MaxSlots : 27;
                            displayName = $"{item.item.itemName} <color=#38BDF8>(+{BackpackExpansionSlotBonus} Slots | {curMax}/{PlayerInventory.HardMaxSlots})</color>";
                        }
                        else
                        {
                            displayName = item.item.defaultQuantity > 1
                                ? $"{item.item.itemName} <color=#90A4AE>x{item.item.defaultQuantity}</color>"
                                : item.item.itemName;
                        }

                        slot.SetData(
                            itemName:   displayName,
                            quantity:   displayPrice, // Quantity field = ราคา
                            icon:       item.item.icon,
                            isEquipped: false,
                            onClickUse: canAfford ? (name) => BuyItem(item.item.itemName) : (Action<string>)null,
                            customButtonText: bagAtMax ? "MAX" : "Buy",
                            customQuantityText: bagAtMax ? $"<color=#90A4AE>MAX ({PlayerInventory.HardMaxSlots}/{PlayerInventory.HardMaxSlots})</color>" : $"<color=yellow>${displayPrice}</color>",
                            explicitItemType: item.item.type
                        );
                    }
                    else // Sell Mode
                    {
                        var pair = sellItems[itemIndex];
                        string itemName = pair.Key;
                        int currentQty = pair.Value;

                        ItemData itemData = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItemByName(itemName) : null;
                        Sprite icon = itemData != null ? itemData.icon : null;
                        bool isEquipped = IsItemCurrentlyEquipped(itemName, itemData);
                        bool blocksLastCopySale = isEquipped && currentQty <= 1;
                        
                        // สมมติราคาขาย = 50% ของราคาซื้อ ถ้าหาเจอใน shopItems, ถ้าไม่เจอให้ขาย 10 บาท
                        int sellPrice = 10;
                        var shopItem = shopItems != null ? shopItems.Find(s => s.item != null && s.item.itemName == itemName) : default;
                        if (shopItem.item != null) sellPrice = Mathf.Max(1, shopItem.price / 2);

                        // ชื่อไอเทม + x จำนวนที่มีในกระเป๋า (เพื่อให้รู้ว่ากำลังจะขายอะไร)
                        string displayName = $"{itemName} <color=#90A4AE>(Owned: {currentQty})</color>";

                        slot.SetData(
                            itemName:   displayName,
                            quantity:   sellPrice, // Quantity = ราคาที่จะได้เงิน
                            icon:       icon,
                            isEquipped: isEquipped,
                            onClickUse: blocksLastCopySale ? (Action<string>)null : (name) => SellItem(itemName, sellPrice),
                            customButtonText: "Sell",
                            customQuantityText: blocksLastCopySale ? "<color=#38BDF8>KEEP 1</color>" : $"<color=yellow>${sellPrice}</color>",
                            explicitItemType: itemData != null ? itemData.type : (ItemType?)null
                        );
                    }
                }
                else
                {
                    // ช่องเกินจากจำนวนสินค้าในหน้านี้ ให้ซ่อนไป
                    slot.gameObject.SetActive(false);
                }
            }
        }

        // =====================================================
        //  Buy / Sell Logic
        // =====================================================

        private void BuyItem(string realItemName)
        {
            if (_playerInventory == null) return;

            List<ShopItemConfig> activeBuyItems = GetEffectiveBuyItems();
            ShopItemConfig item = activeBuyItems != null ? activeBuyItems.Find(s => s.item != null && s.item.itemName == realItemName) : default;
            if (item.item == null) return;

            int price = IsEffectiveFree ? 0 : item.price;

            // Special instant upgrade item: Backpack Expansion (+7 slots, hard cap 70, works even when bag is full!)
            if (IsBackpackExpansionItem(item.item))
            {
                if (!_playerInventory.CanExpandSlots)
                {
                    Debug.Log($"[ShopUI] Backpack already at maximum capacity ({_playerInventory.MaxSlots}/{PlayerInventory.HardMaxSlots})!");
                    RefreshUI();
                    return;
                }

                if (!_playerInventory.CanAfford(price))
                {
                    Debug.LogWarning($"[ShopUI] Not enough money to buy {item.item.itemName} (${price})!");
                    return;
                }

                if (!_playerInventory.SpendMoney(price)) return;

                int added = _playerInventory.ExpandSlots(BackpackExpansionSlotBonus);
                if (added <= 0)
                {
                    if (price > 0) _playerInventory.AddMoney(price);
                    RefreshUI();
                    return;
                }

                PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
                if (DamageNumberManager.Instance != null && localPlayer != null)
                {
                    DamageNumberManager.Instance.SpawnDamageNumber(
                        localPlayer.transform.position + Vector3.up * 2.1f,
                        0f,
                        false,
                        $"+{added} BAG SLOTS ({_playerInventory.MaxSlots}/{PlayerInventory.HardMaxSlots})"
                    );
                }

                Debug.Log($"[ShopUI] Bought {item.item.itemName} for ${price} -> Bag Capacity: {_playerInventory.MaxSlots}/{PlayerInventory.HardMaxSlots}");
                RefreshUI();
                return;
            }

            if (!_playerInventory.CanAfford(price))
            {
                Debug.LogWarning($"[ShopUI] Not enough money to buy {item.item.itemName} (${price})!");
                return;
            }

            int buyQty = Mathf.Max(1, item.item.defaultQuantity);
            if (!_playerInventory.CanAddItem(item.item.itemName, buyQty))
            {
                (TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance)?.ShowInventoryFullFeedback();
                Debug.LogWarning($"[ShopUI] Cannot buy {item.item.itemName}: Inventory is full ({_playerInventory.UsedSlots}/{_playerInventory.MaxSlots})!");
                return;
            }

            if (!_playerInventory.SpendMoney(price)) return;

            // AddItem ให้ตามจำนวน defaultQuantity ที่ตั้งไว้ใน ItemData
            if (!_playerInventory.AddItem(item.item.itemName, buyQty))
            {
                if (price > 0) _playerInventory.AddMoney(price);
                return;
            }

            Debug.Log($"[ShopUI] Bought: {item.item.itemName} x{item.item.defaultQuantity} for ${price}.");
            RefreshUI();
        }

        private void SellItem(string itemName, int sellPrice)
        {
            if (_playerInventory == null) return;

            ItemData itemData = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItemByName(itemName) : null;
            if (_playerInventory.GetItemCount(itemName) <= 1 && IsItemCurrentlyEquipped(itemName, itemData))
            {
                Debug.LogWarning($"[ShopUI] Kept the last equipped copy of {itemName}.");
                RefreshUI();
                return;
            }

            // ถอน 1 ชิ้นจาก Inventory (จำเป็นต้องมีระบบ RemoveItem ใน PlayerInventory)
            bool removed = _playerInventory.RemoveItem(itemName, 1);
            if (removed)
            {
                _playerInventory.AddMoney(sellPrice);
                Debug.Log($"[ShopUI] Sold: {itemName} for ${sellPrice}.");
                RefreshUI();
            }
        }

        // =====================================================
        //  Helpers
        // =====================================================

        private bool IsItemCurrentlyEquipped(string itemName, ItemData itemData)
        {
            if (string.IsNullOrWhiteSpace(itemName) || itemData == null)
                return false;

            bool isWeapon = itemData.type == ItemType.RangedWeapon ||
                            itemData.type == ItemType.MeleeWeapon ||
                            itemData.type == ItemType.ThrowingWeapon;
            if (!isWeapon)
                return false;

            PlayerController player = _playerInventory != null
                ? _playerInventory.GetComponent<PlayerController>()
                : null;
            if (player == null)
                player = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (player == null)
                return false;

            return SameWeaponName(itemName, player.CurrentWeaponName) ||
                   SameWeaponName(itemName, player.CurrentMeleeWeaponName);
        }

        private static bool SameWeaponName(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
                return false;

            string cleanA = a.Trim().Replace(" ", "").Replace("_", "").Replace("-", "").ToLowerInvariant();
            string cleanB = b.Trim().Replace(" ", "").Replace("_", "").Replace("-", "").ToLowerInvariant();
            return cleanA == cleanB;
        }

        private void FindInventory()
        {
            PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (localPlayer == null || localPlayer.IsRemotePlayer)
            {
                PlayerController[] allPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                for (int i = 0; i < allPlayers.Length; i++)
                {
                    if (allPlayers[i] != null && !allPlayers[i].IsRemotePlayer)
                    {
                        localPlayer = allPlayers[i];
                        break;
                    }
                }
            }

            if (localPlayer == null || localPlayer.IsRemotePlayer) return;

            PlayerInventory targetInv = localPlayer.GetComponent<PlayerInventory>();
            if (targetInv == null || targetInv == _playerInventory) return;

            if (_playerInventory != null)
            {
                _playerInventory.OnMoneyChanged -= OnWalletChanged;
            }
            _playerInventory = targetInv;
            _playerInventory.OnMoneyChanged += OnWalletChanged;
        }

        private void OnWalletChanged(int newAmount)
        {
            if (_isOpen) RefreshUI();
        }
    }
}
