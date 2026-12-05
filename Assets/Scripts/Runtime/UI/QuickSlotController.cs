using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastEmpire
{
    /// <summary>
    /// Controller สำหรับจัดการระบบ Quick Slot (ช่อง 1 - 5)
    /// รองรับการใส่ไอเทมทั้งแบบ Drag & Drop และ Hover + กดเลข 1-5
    /// ควบคุมการเลือกใช้งานอาวุธทีละอย่าง (Single Active Weapon/Item)
    /// กดยิง/ฟัน/กินอาหารด้วยการคลิกซ้ายตามไอเทมที่ถืออยู่ในมือ
    /// และดักกรองไอเทมที่ไม่สามารถใส่ Quick Slot ได้ (เช่น กระสุน, วัสดุ)
    /// </summary>
    public class QuickSlotController : MonoBehaviour
    {
        public static QuickSlotController Instance => _instance;
        private static QuickSlotController _instance;

        public const int MaxSlots = 5;
        private const string PrefsPrefix = "QuickSlot_";

        [Header("UI References")]
        [Tooltip("Root GameObject ของ QuickSlot_HUD")]
        [SerializeField] private GameObject quickSlotHUD;

        [Tooltip("รายการ QuickSlotUIItem ทั้ง 5 ช่อง (ถ้าว่างจะ Auto-discover จาก QuickSlot_HUD)")]
        [SerializeField] private List<QuickSlotUIItem> slotItems = new List<QuickSlotUIItem>();

        [Header("External References")]
        [Tooltip("Reference ไปยัง PlayerController ใน Scene (ตั้งค่าผ่าน Inspector หรือ Baker)")]
        [SerializeField] private PlayerController player;

        [Tooltip("Reference ไปยัง PlayerInventory ใน Scene (ตั้งค่าผ่าน Inspector หรือ Baker)")]
        [SerializeField] private PlayerInventory inventory;

        private string[] _slotItemNames = new string[MaxSlots];
        private int _activeSlotIndex = 0;
        private PlayerInventory _inventory;
        private PlayerController _player;
        private bool _isInitialized = false;
        private bool _hasSyncedStartingLoadout = false;
        private bool _hasUserAssignedAnySlot = false;
        private readonly List<List<QuickSlotUIItem>> _mirroredHudSlotBars = new List<List<QuickSlotUIItem>>();

        public int ActiveSlotIndex => _activeSlotIndex;

        public void SetPlayer(PlayerController p, PlayerInventory inv = null)
        {
            if (p != null && p.IsRemotePlayer) return;
            if (_instance != null && _instance != this)
            {
                _instance.SetPlayer(p, inv);
                return;
            }
            player = p;
            _player = p;
            inventory = inv != null ? inv : (p != null ? p.GetComponent<PlayerInventory>() : null);
            _inventory = inventory;
            HookPlayerReferences();
        }

        /// <summary>
        /// เรียกจาก PlayerController.Start() หลัง ApplyStartingCharacterLoadout() เสร็จสิ้น
        /// เพื่อบรรจุปืนและอาวุธระยะประชิดเริ่มต้นจริงของตัวละครลงช่อง 1 และ 2 ทันที (ป้องกันโดนเขียนทับด้วย Rifle/Knife)
        /// </summary>
        public void SyncStartingLoadoutFromPlayer(PlayerController p, PlayerInventory inv = null)
        {
            if (p == null || p.IsRemotePlayer) return;

            // หากมี Singleton ตัวหลักทำงานอยู่แล้ว (เช่นแถบ QuickSlot_HUD ด้านล่างจอ) ให้ส่งต่อไปที่ตัวหลักเสมอ
            // ป้องกันกรณี Inspector ชี้ไปที่ QuickSlotController ตัวซ้ำใน InventoryPanel ที่ยังปิดอยู่
            if (_instance != null && _instance != this)
            {
                _instance.SyncStartingLoadoutFromPlayer(p, inv);
                return;
            }

            _instance = this;
            SetPlayer(p, inv);
            DiscoverSlots();

            if (!_isInitialized)
            {
                _isInitialized = true;
                ClearSavedSlotsOnGameStart();
            }

            if (!_hasUserAssignedAnySlot)
            {
                EnsureDefaultStartingSlots();
                _hasSyncedStartingLoadout = !string.IsNullOrEmpty(_slotItemNames[0]) || !string.IsNullOrEmpty(_slotItemNames[1]);
            }

            SyncActiveSlotIndexWithHeldItem();
            RefreshUI();
        }

        /// <summary>
        /// เตรียมความพร้อมระบบ QuickSlot ตั้งแต่เริ่มเกม แม้ว่า Panel Inventory จะปิดอยู่
        /// รีเซ็ตช่องทั้งหมดและล้าง PlayerPrefs ไม่ให้ไอเทมเก่า (เช่น ขนมปัง) ค้างข้ามเกม
        /// </summary>
        public void EnsureInitialized()
        {
            if (_instance != null && _instance != this)
            {
                _instance.EnsureInitialized();
                return;
            }

            _instance = this;
            HookPlayerReferences();

            if (!_isInitialized)
            {
                _isInitialized = true;
                DiscoverSlots();
                ClearSavedSlotsOnGameStart();
            }

            // ซิงก์อาวุธเริ่มต้นจริงจาก PlayerController ทันทีที่ Inventory/อาวุธเริ่มต้นพร้อมจริงเท่านั้น
            if (!_hasSyncedStartingLoadout && !_hasUserAssignedAnySlot && IsPlayerLoadoutReady())
            {
                EnsureDefaultStartingSlots();
                _hasSyncedStartingLoadout = !string.IsNullOrEmpty(_slotItemNames[0]) || !string.IsNullOrEmpty(_slotItemNames[1]);
                SyncActiveSlotIndexWithHeldItem();
                RefreshUI();
            }
        }

        private bool IsPlayerLoadoutReady()
        {
            if (_player == null || _player.IsRemotePlayer) return false;

            if (_player.WeaponsList != null)
            {
                for (int i = 0; i < _player.WeaponsList.Count; i++)
                {
                    string wName = _player.WeaponsList[i].weaponName;
                    if (!string.IsNullOrEmpty(wName) && _player.HasRangedWeaponAccess(wName))
                        return true;
                }
            }

            if (_player.MeleeWeaponsList != null)
            {
                for (int i = 0; i < _player.MeleeWeaponsList.Count; i++)
                {
                    string mName = _player.MeleeWeaponsList[i].weaponName;
                    if (!string.IsNullOrEmpty(mName) && _player.HasMeleeWeaponAccess(mName))
                        return true;
                }
            }

            return false;
        }

        public void ClearSavedSlotsOnGameStart()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                PlayerPrefs.DeleteKey($"{PrefsPrefix}{i}");
                _slotItemNames[i] = "";
            }
            _hasSyncedStartingLoadout = false;
            _hasUserAssignedAnySlot = false;
            PlayerPrefs.Save();
        }

        private void Awake()
        {
            if (_instance == null || _instance == this)
            {
                _instance = this;
            }
            else
            {
                // ถ้า Instance เดิมไม่มีช่อง slots (เช่น เป็น dummy) ให้แทนที่ด้วยตัว UI จริงใน Scene
                if (_instance.slotItems == null || _instance.slotItems.Count == 0)
                {
                    _instance = this;
                }
                else
                {
                    // ให้ตัวหลักค้นหาแถบ slot ของ GameObject นี้ไปซิงค์ด้วยก่อนลบ Component ที่ซ้ำออก
                    _instance.DiscoverSlots();
                    _instance.RefreshUI();
                    Destroy(this); // ทำลายเฉพาะ Component ที่ซ้ำ ห้ามทำลาย GameObject UI ของ Scene เด็ดขาด!
                    return;
                }
            }

            EnsureInitialized();
        }

        private void Start()
        {
            if (_instance != null && _instance != this) return;
            EnsureInitialized();
        }

        private void OnEnable()
        {
            if (_instance != null && _instance != this) return;
            EnsureInitialized();
            DiscoverSlots();
            RefreshUI();
        }

        private void OnDestroy()
        {
            UnhookPlayerReferences();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void HookPlayerReferences()
        {
            // ใน Co-op หรือเมื่อตัวละครถูกสร้างใหม่ ต้องอัปเดตไปจับ Local Player ที่ Active จริงเสมอ
            PlayerController activeLocal = (PlayerController.Instance != null && !PlayerController.Instance.IsRemotePlayer && PlayerController.Instance.isActiveAndEnabled)
                ? PlayerController.Instance
                : null;

            bool needRebindPlayer = _player == null || !_player.isActiveAndEnabled || _player.IsRemotePlayer ||
                                    (activeLocal != null && _player != activeLocal);

            if (needRebindPlayer)
            {
                UnhookPlayerReferences();
                _player = activeLocal;

                if (_player == null && player != null && !player.IsRemotePlayer && player.isActiveAndEnabled)
                {
                    _player = player;
                }

                if (_player == null)
                {
                    PlayerController[] allPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                    for (int i = 0; i < allPlayers.Length; i++)
                    {
                        if (allPlayers[i] != null && !allPlayers[i].IsRemotePlayer && allPlayers[i].isActiveAndEnabled)
                        {
                            _player = allPlayers[i];
                            break;
                        }
                    }
                }

                if (_player != null)
                {
                    player = _player;
                    _player.OnAmmoChanged -= RefreshUI;
                    _player.OnAmmoChanged += RefreshUI;
                    _inventory = null; // บังคับผูก Inventory ของ Player ตัวใหม่ด้วย
                }
            }

            if (_inventory == null)
            {
                _inventory = _player != null ? _player.GetComponent<PlayerInventory>() : inventory;
                if (_inventory != null)
                {
                    inventory = _inventory;
                    _inventory.OnInventoryChanged -= RefreshUI;
                    _inventory.OnInventoryChanged += RefreshUI;
                }
            }
        }

        private void UnhookPlayerReferences()
        {
            if (_player != null)
            {
                _player.OnAmmoChanged -= RefreshUI;
            }

            if (_inventory != null)
            {
                _inventory.OnInventoryChanged -= RefreshUI;
            }
        }

        /// <summary>
        /// ตรวจสอบว่าไอเทมนี้สามารถใส่ใน Quick Slot และถือในมือได้หรือไม่
        /// ห้ามกระสุน (Ammo), วัตถุดิบ (Material), ไอเทมเบ็ดเตล็ด (ETC)
        /// อนุญาต: ปืน (RangedWeapon), อาวุธประชิด (MeleeWeapon), อาวุธขว้าง (ThrowingWeapon), ยา (Potion), อาหาร (Bread)
        /// </summary>
        public static bool IsItemQuickSlotEligible(string itemName)
        {
            if (string.IsNullOrEmpty(itemName) || itemName == "- Empty -")
                return false;

            string clean = itemName.Trim().ToLower();

            // ดักกระสุนทุกชนิด ป้องกันการเอาใส่ quick slot แล้วเกิดบัคไร้รูป/บัคมือเปล่า
            if (clean.Contains("ammo") || clean.Contains("bullet") || clean.Contains("shell") || clean.Contains("cartridge") || clean.Contains("bolt"))
            {
                return false;
            }

            if (ItemDatabase.Instance != null)
            {
                ItemData item = ItemDatabase.Instance.GetItemByName(itemName);
                if (item != null)
                {
                    if (item.type == ItemType.Ammo || item.type == ItemType.Material)
                        return false;

                    return item.type == ItemType.RangedWeapon ||
                           item.type == ItemType.MeleeWeapon ||
                           item.type == ItemType.ThrowingWeapon ||
                           item.type == ItemType.Potion ||
                           item.type == ItemType.Bread ||
                           item.type == ItemType.Water ||
                           NightCombatItemManager.IsOneShotNightCombatItem(item.itemName) ||
                           item.waterRestorationValue > 0f ||
                           item.sanityRestorationValue > 0f ||
                           item.restorationValue > 0f;
                }
            }

            // Fallback เช็คชื่อถ้ายังไม่โหลด ItemDatabase
            if (NightCombatItemManager.IsOneShotNightCombatItem(itemName))
                return true;
            if (clean.Contains("knife") || clean.Contains("bat") || clean.Contains("sword") || clean.Contains("axe") || clean.Contains("dagger"))
                return true;
            if (clean.Contains("pistol") || clean.Contains("rifle") || clean.Contains("shotgun") || clean.Contains("smg") || clean.Contains("revolver") || clean.Contains("crossbow"))
                return true;
            if (clean.Contains("bread") || clean.Contains("potion") || clean.Contains("medkit") || clean.Contains("food") || clean.Contains("apple") ||
                clean.Contains("coffee") || clean.Contains("tea") || clean.Contains("water") || clean.Contains("drink") || clean.Contains("cigarette") || clean.Contains("sedative") || clean.Contains("cassette"))
                return true;

            return false;
        }

        /// <summary>
        /// ตั้งค่าเริ่มต้นจากอาวุธจริงของตัวละคร: ช่อง 1 = ปืนเริ่มต้นที่ถือครองจริง, ช่อง 2 = อาวุธระยะประชิดเริ่มต้นที่ถือครองจริง
        /// ไม่เขียนทับช่องที่ผู้เล่นตั้งค่าเองไว้แล้ว และไม่ hardcode Rifle/Knife ทับของตัวละครอื่น (เช่น Shotgun + Baseball Bat ของ Rebel)
        /// </summary>
        public void EnsureDefaultStartingSlots()
        {
            HookPlayerReferences();
            if (_player == null) return;

            // ช่อง 1 (Index 0): ปืนเริ่มต้นจริงของตัวละคร
            string startingGun = "";
            if (!string.IsNullOrEmpty(_player.CurrentWeaponName) && _player.HasRangedWeaponAccess(_player.CurrentWeaponName))
            {
                startingGun = _player.CurrentWeaponName;
            }
            if (string.IsNullOrEmpty(startingGun) && _player.ActiveCharacterData != null && _player.ActiveCharacterData.startingWeapons != null)
            {
                for (int i = 0; i < _player.ActiveCharacterData.startingWeapons.Count; i++)
                {
                    string sw = _player.ActiveCharacterData.startingWeapons[i];
                    if (string.IsNullOrEmpty(sw)) continue;
                    if (_player.WeaponsList != null &&
                        _player.WeaponsList.Exists(w => !string.IsNullOrEmpty(w.weaponName) && w.weaponName.Equals(sw, StringComparison.OrdinalIgnoreCase)) &&
                        _player.HasRangedWeaponAccess(sw))
                    {
                        startingGun = sw;
                        break;
                    }
                }
            }
            if (string.IsNullOrEmpty(startingGun) && _player.WeaponsList != null)
            {
                for (int i = 0; i < _player.WeaponsList.Count; i++)
                {
                    string wName = _player.WeaponsList[i].weaponName;
                    if (!string.IsNullOrEmpty(wName) && _player.HasRangedWeaponAccess(wName))
                    {
                        startingGun = wName;
                        break;
                    }
                }
            }
            _slotItemNames[0] = startingGun;

            // ช่อง 2 (Index 1): อาวุธระยะประชิดเริ่มต้นจริงของตัวละคร (เช่น Baseball Bat, Katana, Sledgehammer, Knife, Survival Spear)
            string startingMelee = "";
            if (!string.IsNullOrEmpty(_player.CurrentMeleeWeaponName) && _player.HasMeleeWeaponAccess(_player.CurrentMeleeWeaponName))
            {
                startingMelee = _player.CurrentMeleeWeaponName;
            }
            if (string.IsNullOrEmpty(startingMelee) && _player.ActiveCharacterData != null && _player.ActiveCharacterData.startingWeapons != null)
            {
                for (int i = 0; i < _player.ActiveCharacterData.startingWeapons.Count; i++)
                {
                    string sw = _player.ActiveCharacterData.startingWeapons[i];
                    if (string.IsNullOrEmpty(sw)) continue;
                    if (_player.MeleeWeaponsList != null &&
                        _player.MeleeWeaponsList.Exists(m => !string.IsNullOrEmpty(m.weaponName) && m.weaponName.Equals(sw, StringComparison.OrdinalIgnoreCase)) &&
                        _player.HasMeleeWeaponAccess(sw))
                    {
                        startingMelee = sw;
                        break;
                    }
                }
            }
            if (string.IsNullOrEmpty(startingMelee) && _player.MeleeWeaponsList != null)
            {
                for (int i = 0; i < _player.MeleeWeaponsList.Count; i++)
                {
                    string mName = _player.MeleeWeaponsList[i].weaponName;
                    if (!string.IsNullOrEmpty(mName) && _player.HasMeleeWeaponAccess(mName))
                    {
                        startingMelee = mName;
                        break;
                    }
                }
            }
            _slotItemNames[1] = startingMelee;

            // ช่อง 3 - 5: คงค่าเดิมถ้าผู้เล่นเคยใส่ไว้ ไม่งั้นให้เป็นว่าง
            for (int i = 2; i < MaxSlots; i++)
            {
                if (_slotItemNames[i] == null) _slotItemNames[i] = "";
            }
        }

        /// <summary>
        /// ค้นหา QuickSlot1 - QuickSlot5 (หรือ Q1 - Q5) ทั้งบนตัวหลักและบน QuickSlot_HUD อื่นๆ ในฉาก (เช่นแถบล่างหน้าจอ)
        /// </summary>
        public void DiscoverSlots()
        {
            if (quickSlotHUD == null)
            {
                quickSlotHUD = gameObject;
            }

            if (slotItems == null)
            {
                slotItems = new List<QuickSlotUIItem>();
            }

            if (slotItems.Count < MaxSlots && quickSlotHUD != null)
            {
                slotItems.Clear();
                CollectSlotsUnderRoot(quickSlotHUD.transform, slotItems);
            }

            DiscoverMirroredHudSlotBars();
        }

        private static void CollectSlotsUnderRoot(Transform root, List<QuickSlotUIItem> destination)
        {
            if (root == null || destination == null) return;
            Transform panelT = root.Find("Panel");
            Transform searchRoot = panelT != null ? panelT : root;

            for (int i = 0; i < MaxSlots; i++)
            {
                Transform childT = searchRoot.Find($"QuickSlot{i + 1}")
                                ?? searchRoot.Find($"Q{i + 1}");
                if (childT == null && i < searchRoot.childCount)
                {
                    childT = searchRoot.GetChild(i);
                }

                if (childT != null)
                {
                    QuickSlotUIItem uiItem = childT.GetComponent<QuickSlotUIItem>();
                    if (uiItem == null)
                    {
                        uiItem = childT.gameObject.AddComponent<QuickSlotUIItem>();
                    }
                    uiItem.Setup(i);
                    destination.Add(uiItem);
                }
            }
        }

        /// <summary>
        /// ค้นหาแถบ QuickSlot_HUD อื่นๆ ใน Scene (เช่นแถบ QuickSlot_HUD ที่มี Q1..Q5 ด้านล่างจอ)
        /// เพื่อให้ซิงค์ไอคอน จำนวน และไฮไลต์ช่องที่ถืออยู่กับ Inventory QuickSlot พร้อมกัน 100%
        /// </summary>
        private void DiscoverMirroredHudSlotBars()
        {
            // ล้างรายการที่ถูก Destroy ไปแล้ว
            for (int b = _mirroredHudSlotBars.Count - 1; b >= 0; b--)
            {
                var bar = _mirroredHudSlotBars[b];
                if (bar == null || bar.Count == 0 || bar[0] == null)
                {
                    _mirroredHudSlotBars.RemoveAt(b);
                }
            }

            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int c = 0; c < canvases.Length; c++)
            {
                Canvas canvas = canvases[c];
                if (canvas == null) continue;

                Transform[] all = canvas.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < all.Length; t++)
                {
                    Transform candidate = all[t];
                    if (candidate == null) continue;
                    if (!candidate.name.Equals("QuickSlot_HUD", StringComparison.OrdinalIgnoreCase)) continue;
                    if (quickSlotHUD != null && candidate.gameObject == quickSlotHUD) continue;

                    // เช็คว่าเป็นแถบที่มี Q1..Q5 หรือ QuickSlot1..5 จริงๆ
                    Transform searchRoot = candidate.Find("Panel") ?? candidate;
                    bool hasSlotChildren = searchRoot.Find("Q1") != null || searchRoot.Find("QuickSlot1") != null;
                    if (!hasSlotChildren) continue;

                    // กันเพิ่มซ้ำถ้าเคยลงทะเบียนไว้แล้ว
                    bool alreadyRegistered = false;
                    for (int b = 0; b < _mirroredHudSlotBars.Count; b++)
                    {
                        if (_mirroredHudSlotBars[b].Count > 0 &&
                            _mirroredHudSlotBars[b][0] != null &&
                            _mirroredHudSlotBars[b][0].transform.IsChildOf(candidate))
                        {
                            alreadyRegistered = true;
                            break;
                        }
                    }
                    if (alreadyRegistered) continue;

                    List<QuickSlotUIItem> barSlots = new List<QuickSlotUIItem>(MaxSlots);
                    CollectSlotsUnderRoot(candidate, barSlots);
                    if (barSlots.Count > 0)
                    {
                        _mirroredHudSlotBars.Add(barSlots);
                    }
                }
            }
        }

        private void LoadSavedSlots()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                string val = PlayerPrefs.GetString($"{PrefsPrefix}{i}", "");
                // ล้างไอเทมที่ไม่ผ่านเงื่อนไข (เช่น ถ้าผู้เล่นเคยลากกระสุนลง slot ไว้ก่อนหน้า)
                if (!string.IsNullOrEmpty(val) && !IsItemQuickSlotEligible(val))
                {
                    val = "";
                    PlayerPrefs.DeleteKey($"{PrefsPrefix}{i}");
                }
                _slotItemNames[i] = val;
            }
        }

        private void SaveSlot(int index)
        {
            if (index < 0 || index >= MaxSlots) return;
            string val = _slotItemNames[index] ?? "";
            if (string.IsNullOrEmpty(val))
            {
                PlayerPrefs.DeleteKey($"{PrefsPrefix}{index}");
            }
            else
            {
                PlayerPrefs.SetString($"{PrefsPrefix}{index}", val);
            }
            PlayerPrefs.Save();
        }

        // =====================================================
        //  Public API
        // =====================================================

        /// <summary>
        /// บรรจุไอเทมลง Quick Slot
        /// </summary>
        public void AssignSlot(int index, string itemName)
        {
            EnsureInitialized();
            if (index < 0 || index >= MaxSlots) return;
            if (string.IsNullOrEmpty(itemName) || itemName == "- Empty -") return;

            // ตรวจสอบความถูกต้องของไอเทม
            if (!IsItemQuickSlotEligible(itemName))
            {
                Debug.LogWarning($"[QuickSlot] Rejecting '{itemName}': Item is not eligible for quick slot (Ammo/Material cannot be assigned).");
                return;
            }

            if (ItemDatabase.Instance != null)
            {
                var itemData = ItemDatabase.Instance.GetItemByName(itemName);
                if (itemData != null && !string.IsNullOrEmpty(itemData.itemName))
                {
                    itemName = itemData.itemName;
                }
            }

            _hasUserAssignedAnySlot = true;
            _slotItemNames[index] = itemName;
            SaveSlot(index);
            RefreshUI();

            Debug.Log($"[QuickSlot] Assigned Slot {index + 1}: {itemName}");
        }

        /// <summary>
        /// เคลียร์ Quick Slot ให้ว่าง
        /// </summary>
        public void ClearSlot(int index)
        {
            EnsureInitialized();
            if (index < 0 || index >= MaxSlots) return;

            ClearSlotDataOnly(index);
            RefreshUI();
            Debug.Log($"[QuickSlot] Cleared Slot {index + 1}");
        }

        private void ClearSlotDataOnly(int index)
        {
            if (index < 0 || index >= MaxSlots) return;

            _slotItemNames[index] = "";
            SaveSlot(index);

            if (_activeSlotIndex == index)
            {
                SwitchToAvailableWeapon();
            }
        }

        /// <summary>
        /// ใช้งานหรือเลือก Quick Slot (รองรับทั้ง UseSlot และ SelectSlot)
        /// </summary>
        public void UseSlot(int index)
        {
            SelectSlot(index);
        }

        public bool HasSlot(int index)
        {
            EnsureInitialized();
            if (index < 0 || index >= MaxSlots) return false;
            return !string.IsNullOrEmpty(_slotItemNames[index]);
        }

        public string GetSlotItem(int index)
        {
            EnsureInitialized();
            if (index < 0 || index >= MaxSlots) return null;
            return _slotItemNames[index];
        }

        /// <summary>
        /// เลือกช่อง Quick Slot เพื่อถือในมือ (กดเลข 1 - 5 หรือคลิกที่ช่อง Quick Slot)
        /// สามารถเป็นปืน, มีด, หรือของกิน (Bread/Potion)
        /// </summary>
        public void SelectSlot(int index)
        {
            EnsureInitialized();
            if (index < 0 || index >= MaxSlots) return;

            string itemName = _slotItemNames[index];
            if (string.IsNullOrEmpty(itemName))
            {
                Debug.Log($"[QuickSlot] Slot {index + 1} is empty.");
                return;
            }

            if (!IsItemQuickSlotEligible(itemName))
            {
                Debug.LogWarning($"[QuickSlot] Slot {index + 1} contains ineligible item '{itemName}'.");
                return;
            }

            HookPlayerReferences();
            if (_player == null) return;

            ItemData itemData = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItemByName(itemName) : null;
            ItemType itemType = itemData != null ? itemData.type : ItemType.ETC;
            string cleanItem = itemName.ToLower();

            bool isRanged = (itemType == ItemType.RangedWeapon || itemType == ItemType.ThrowingWeapon) ||
                            cleanItem.Contains("grenade") || cleanItem.Contains("bomb") ||
                            (_player.WeaponsList != null && _player.WeaponsList.Exists(w => w.weaponName.Equals(itemName, StringComparison.OrdinalIgnoreCase)));

            bool isMelee = (itemType == ItemType.MeleeWeapon) ||
                           (_player.MeleeWeaponsList != null && _player.MeleeWeaponsList.Exists(m => m.weaponName.Equals(itemName, StringComparison.OrdinalIgnoreCase)));

            if ((isRanged && !_player.HasRangedWeaponAccess(itemName)) ||
                (isMelee && !_player.HasMeleeWeaponAccess(itemName)))
            {
                Debug.Log($"[QuickSlot] Slot {index + 1} ('{itemName}') is not in inventory (dimmed 50%).");
                RefreshUI();
                return;
            }

            bool isConsumable = (itemType == ItemType.Potion || itemType == ItemType.Bread || itemType == ItemType.Water ||
                                 NightCombatItemManager.IsOneShotNightCombatItem(itemName) ||
                                 (itemData != null && (itemData.waterRestorationValue > 0f || itemData.sanityRestorationValue > 0f || itemData.restorationValue > 0f)) ||
                                 cleanItem.Contains("coffee") || cleanItem.Contains("tea") || cleanItem.Contains("water") || cleanItem.Contains("drink"));

            if (isRanged)
            {
                _activeSlotIndex = index;
                _player.SetHeldRangedWeapon(itemName);
                Debug.Log($"[QuickSlot] Selected Ranged Weapon: {itemName} (Slot {index + 1})");
            }
            else if (isMelee)
            {
                _activeSlotIndex = index;
                _player.SetHeldMeleeWeapon(itemName);
                Debug.Log($"[QuickSlot] Selected Melee Weapon: {itemName} (Slot {index + 1})");
            }
            else if (isConsumable)
            {
                int count = _inventory != null ? _inventory.GetItemCount(itemName) : 0;
                if (count <= 0)
                {
                    Debug.Log($"[QuickSlot] Cannot select {itemName}: You don't have any in inventory.");
                    return;
                }

                _activeSlotIndex = index;
                _player.SetHeldConsumable(itemName);
                Debug.Log($"[QuickSlot] Selected Consumable to Hand: {itemName} (Slot {index + 1})");
            }
            else
            {
                // Fallback attempt
                _activeSlotIndex = index;
                _player.SetHeldRangedWeapon(itemName);
            }

            RefreshUI();
            _player.NotifyWeaponChanged();
        }

        /// <summary>
        /// ใช้ไอเทมประเภท Consumable ที่กำลังถืออยู่ในมือเมื่อผู้เล่นคลิกซ้าย
        /// </summary>
        public void UseActiveHeldItem()
        {
            HookPlayerReferences();
            if (_player == null || _inventory == null) return;

            if (!_player.IsHoldingConsumable) return;

            string consumableName = _player.HeldConsumableName;
            if (string.IsNullOrEmpty(consumableName)) return;

            int countBefore = _inventory.GetItemCount(consumableName);
            if (countBefore <= 0)
            {
                SwitchToAvailableWeapon();
                RefreshUI();
                return;
            }

            bool used = _inventory.UseItem(consumableName);
            if (used)
            {
                Debug.Log($"[QuickSlot] Left-click used consumable: {consumableName}");
                int countAfter = _inventory.GetItemCount(consumableName);
                if (countAfter <= 0)
                {
                    // กินหมดแล้ว คงไอเทมไว้ในช่อง QuickSlot แต่หรี่ความจางเหลือ 50% และสลับกลับไปถืออาวุธ
                    SwitchToAvailableWeapon();
                }
                else
                {
                    _player.NotifyWeaponChanged();
                }
            }

            RefreshUI();
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            {
                InventoryUI.Instance.RefreshUI();
            }
        }

        /// <summary>
        /// สลับกลับไปถืออาวุธหลักที่มีใน Quick Slot ช่อง 1 หรือ 2 หรืออาวุธที่มี
        /// </summary>
        public void SwitchToAvailableWeapon()
        {
            HookPlayerReferences();
            if (_player == null) return;

            // พยายามเลือกช่อง 0 ก่อน (ปืน)
            if (!string.IsNullOrEmpty(_slotItemNames[0]) && IsItemQuickSlotEligible(_slotItemNames[0]) &&
                (_player.HasRangedWeaponAccess(_slotItemNames[0]) || _player.HasMeleeWeaponAccess(_slotItemNames[0])))
            {
                SelectSlot(0);
                return;
            }

            // พยายามเลือกช่อง 1 (มีด)
            if (!string.IsNullOrEmpty(_slotItemNames[1]) && IsItemQuickSlotEligible(_slotItemNames[1]) &&
                (_player.HasRangedWeaponAccess(_slotItemNames[1]) || _player.HasMeleeWeaponAccess(_slotItemNames[1])))
            {
                SelectSlot(1);
                return;
            }

            // Fallback to an owned weapon, never a catalog weapon that is absent from inventory.
            if (_player.WeaponsList != null && _player.WeaponsList.Count > 0)
            {
                for (int i = 0; i < _player.WeaponsList.Count; i++)
                {
                    string name = _player.WeaponsList[i].weaponName;
                    if (!_player.HasRangedWeaponAccess(name)) continue;
                    _player.SetHeldRangedWeapon(name);
                    return;
                }
            }

            if (_player.MeleeWeaponsList != null && _player.MeleeWeaponsList.Count > 0)
            {
                for (int i = 0; i < _player.MeleeWeaponsList.Count; i++)
                {
                    string name = _player.MeleeWeaponsList[i].weaponName;
                    if (!_player.HasMeleeWeaponAccess(name)) continue;
                    _player.SetHeldMeleeWeapon(name);
                    return;
                }
            }

            _player.SwitchToWeapon(-1);
            _player.SwitchToMeleeWeapon(-1);
        }

        /// <summary>
        /// อัปเดตการแสดงผล HUD ทั้ง 5 ช่อง และไฮไลต์ช่องที่กำลังเลือกอยู่
        /// ตรวจสอบอัตโนมัติ: ถ้าไม่มีของ (count <= 0 หรือไม่ได้ถือครอง) ให้เคลียร์ QuickSlot ให้ว่างทันที
        /// </summary>
        public void RefreshUI()
        {
            if (slotItems == null || slotItems.Count == 0 || _mirroredHudSlotBars.Count == 0)
            {
                DiscoverSlots();
            }

            HookPlayerReferences();

            // ซิงก์อาวุธเริ่มต้นอัตโนมัติทันทีที่ Inventory/Loadout ของตัวละครพร้อม (รองรับทั้ง Solo, Co-op และกรณี Awake รันก่อน PlayerController.Start)
            if (!_hasSyncedStartingLoadout && !_hasUserAssignedAnySlot && IsPlayerLoadoutReady())
            {
                EnsureDefaultStartingSlots();
                _hasSyncedStartingLoadout = !string.IsNullOrEmpty(_slotItemNames[0]) || !string.IsNullOrEmpty(_slotItemNames[1]);
            }

            SyncActiveSlotIndexWithHeldItem();

            for (int i = 0; i < MaxSlots; i++)
            {
                string itemName = _slotItemNames[i];
                if (string.IsNullOrEmpty(itemName))
                {
                    ApplySlotDataToAllBars(i, "", null, 0, false, false);
                    continue;
                }

                ItemData itemData = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItemByName(itemName) : null;
                Sprite icon = itemData != null ? itemData.icon : null;
                int count = _inventory != null ? _inventory.GetItemCount(itemName) : 0;

                bool isConsumable = false;
                bool isWeapon = false;
                if (itemData != null)
                {
                    isConsumable = itemData.type == ItemType.Potion || itemData.type == ItemType.Bread || itemData.type == ItemType.Water ||
                                   NightCombatItemManager.IsOneShotNightCombatItem(itemData.itemName) ||
                                   itemData.waterRestorationValue > 0f || itemData.sanityRestorationValue > 0f || itemData.restorationValue > 0f;
                    isWeapon = itemData.type == ItemType.RangedWeapon || itemData.type == ItemType.MeleeWeapon || itemData.type == ItemType.ThrowingWeapon;
                }
                else
                {
                    string lower = itemName.ToLower();
                    isConsumable = lower.Contains("bread") || lower.Contains("potion") || lower.Contains("food");
                    isWeapon = !isConsumable;
                }

                // ตรวจสอบว่ามีของใน Inventory หรือไม่ — ถ้าเป็น 0 หรือไม่มีในกระเป๋า ให้คงไอคอนไว้แต่ลดความจางเหลือ 50% (ไม่ลบทิ้ง)
                bool isAvailableInInventory = true;
                if (isWeapon)
                {
                    if (_player != null)
                    {
                        isAvailableInInventory = _player.HasRangedWeaponAccess(itemName) || _player.HasMeleeWeaponAccess(itemName);
                    }
                    else if (_inventory != null)
                    {
                        isAvailableInInventory = count > 0;
                    }
                }
                else
                {
                    if (_inventory != null)
                    {
                        isAvailableInInventory = count > 0;
                    }
                }

                bool isSelected = isAvailableInInventory && (i == _activeSlotIndex);
                bool showCount = isConsumable || (itemData != null && itemData.type == ItemType.ThrowingWeapon) || count > 1;
                ApplySlotDataToAllBars(i, itemName, icon, count, showCount, isSelected, isAvailableInInventory);
            }
        }

        private void SyncActiveSlotIndexWithHeldItem()
        {
            if (_player == null) return;

            string heldName = null;
            if (_player.IsHoldingConsumable)
            {
                heldName = _player.HeldConsumableName;
            }
            else if (_player.IsHoldingMelee)
            {
                heldName = _player.CurrentMeleeWeaponName;
            }
            else
            {
                heldName = _player.CurrentWeaponName;
            }

            if (string.IsNullOrEmpty(heldName)) return;

            // Keep current slot if it already matches the held item
            if (_activeSlotIndex >= 0 && _activeSlotIndex < MaxSlots &&
                !string.IsNullOrEmpty(_slotItemNames[_activeSlotIndex]) &&
                _slotItemNames[_activeSlotIndex].Equals(heldName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            for (int i = 0; i < MaxSlots; i++)
            {
                if (!string.IsNullOrEmpty(_slotItemNames[i]) &&
                    _slotItemNames[i].Equals(heldName, StringComparison.OrdinalIgnoreCase))
                {
                    _activeSlotIndex = i;
                    return;
                }
            }
        }

        private void ApplySlotDataToAllBars(int index, string itemName, Sprite icon, int count, bool showCount, bool isSelected, bool isAvailableInInventory = true)
        {
            if (slotItems != null && index < slotItems.Count && slotItems[index] != null)
            {
                slotItems[index].SetData(itemName, icon, count, showCount, isSelected, isAvailableInInventory);
            }

            for (int b = 0; b < _mirroredHudSlotBars.Count; b++)
            {
                var bar = _mirroredHudSlotBars[b];
                if (bar != null && index < bar.Count && bar[index] != null)
                {
                    bar[index].SetData(itemName, icon, count, showCount, isSelected, isAvailableInInventory);
                }
            }
        }
    }
}
