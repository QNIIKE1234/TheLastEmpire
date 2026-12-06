using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    [System.Serializable]
    public struct LootSlot
    {
        public string itemName;
        public int quantity;

        public LootSlot(string name, int qty)
        {
            itemName = name;
            quantity = qty;
        }
    }

    [System.Serializable]
    public struct RandomLootEntry
    {
        public string itemName;
        [Tooltip("Minimum quantity spawned if this item rolls successfully.")]
        public int minQuantity;
        [Tooltip("Maximum quantity spawned if this item rolls successfully.")]
        public int maxQuantity;
        [Range(0f, 1f)]
        [Tooltip("Drop probability (0.0 = 0%, 1.0 = 100%).")]
        public float dropProbability;

        public RandomLootEntry(string name, int min, int max, float prob)
        {
            itemName = name;
            minQuantity = min;
            maxQuantity = max;
            dropProbability = prob;
        }
    }

    public class LootContainer : MonoBehaviour
    {
        public static readonly List<LootContainer> ActiveContainers = new List<LootContainer>();

        [Header("Loot Container Details")]
        [Tooltip("Name of the container displayed in the UI (e.g. Wooden Crate, Locker, Dead Corpse).")]
        public string containerName = "Wood Crate";

        [Tooltip("จำนวนช่องเก็บของสูงสุดของสิ่งปลูกสร้าง/ภาชนะนี้ (ขั้นต่ำ 18 ช่อง, มากสุด 30 ช่อง)")]
        [Range(18, 30)]
        public int maxStorageSlots = 24;
        
        [Tooltip("The amount of money contained inside (overridden if randomizeLoot is enabled).")]
        public int moneyAmount = 0;

        [Tooltip("Items inside this container (overridden if randomizeLoot is enabled).")]
        public List<LootSlot> itemsInside = new List<LootSlot>();

        [Header("Random Loot Configuration")]
        [Tooltip("If checked, moneyAmount and itemsInside will be randomized at startup using possibleLoot settings.")]
        public bool randomizeLoot = false;

        [Tooltip("Minimum random cash spawned.")]
        public int minRandomCash = 0;
        
        [Tooltip("Maximum random cash spawned.")]
        public int maxRandomCash = 30;

        [Tooltip("The list of possible items that can drop from this container.")]
        public List<RandomLootEntry> possibleLoot = new List<RandomLootEntry>();

        [Header("Status")]
        public bool isSearched = false;

        [Header("Interaction Radius")]
        public float interactionRadius = 2.0f;

        private Collider _cachedCollider;

        /// <summary>
        /// Measures distance from a world point to the closest edge of this container's collider
        /// (falls back to transform.position). Ensures large vehicles (Police SUV/Sedan, Fire Truck, Bus)
        /// are lootable cleanly from hood, side doors, and rear trunk alike!
        /// </summary>
        public float GetDistanceToPoint(Vector3 worldPoint)
        {
            if (_cachedCollider == null)
            {
                _cachedCollider = GetComponent<Collider>() ?? GetComponentInChildren<Collider>();
            }

            if (_cachedCollider != null && _cachedCollider.enabled)
            {
                Vector3 closest = _cachedCollider.ClosestPoint(worldPoint);
                Vector2 a = new Vector2(worldPoint.x, worldPoint.z);
                Vector2 b = new Vector2(closest.x, closest.z);
                return Vector2.Distance(a, b);
            }

            return Vector3.Distance(worldPoint, transform.position);
        }

        public int UsedSlots => itemsInside != null ? itemsInside.Count : 0;

        /// <summary>
        /// คำนวณจำนวนไอเทมสูงสุดที่ยังสามารถฝากเพิ่มลงในภาชนะนี้ได้ตามกฎ MaxStackSize และ maxStorageSlots
        /// </summary>
        public int GetSpaceForItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return 0;
            if (itemsInside == null) itemsInside = new List<LootSlot>();

            int maxStack = PlayerInventory.GetMaxStackSize(itemName);
            int freeSlots = Mathf.Max(0, maxStorageSlots - itemsInside.Count);

            if (maxStack <= 1)
            {
                return freeSlots;
            }

            int totalSpace = freeSlots * maxStack;
            string clean = itemName.Trim().ToLowerInvariant();
            for (int i = 0; i < itemsInside.Count; i++)
            {
                if (!string.IsNullOrEmpty(itemsInside[i].itemName) &&
                    itemsInside[i].itemName.Trim().ToLowerInvariant() == clean)
                {
                    totalSpace += Mathf.Max(0, maxStack - itemsInside[i].quantity);
                }
            }
            return totalSpace;
        }

        public bool CanAddItem(string itemName, int quantity = 1)
        {
            if (string.IsNullOrEmpty(itemName) || quantity <= 0) return false;
            return GetSpaceForItem(itemName) >= quantity;
        }

        /// <summary>
        /// เพิ่มไอเทมลงในภาชนะ (เติมเข้ากองเดิมก่อนแล้วจึงเปิดช่องใหม่ตาม maxStorageSlots)
        /// คืนค่าจำนวนที่เพิ่มสำเร็จจริง
        /// </summary>
        public int AddItem(string itemName, int quantity)
        {
            if (string.IsNullOrEmpty(itemName) || quantity <= 0) return 0;
            if (itemsInside == null) itemsInside = new List<LootSlot>();

            string trimmed = itemName.Trim();
            string clean = trimmed.ToLowerInvariant();
            int maxStack = PlayerInventory.GetMaxStackSize(trimmed);
            int remaining = quantity;

            if (maxStack > 1)
            {
                for (int i = 0; i < itemsInside.Count && remaining > 0; i++)
                {
                    if (!string.IsNullOrEmpty(itemsInside[i].itemName) &&
                        itemsInside[i].itemName.Trim().ToLowerInvariant() == clean)
                    {
                        int space = maxStack - itemsInside[i].quantity;
                        if (space > 0)
                        {
                            int toAdd = Mathf.Min(space, remaining);
                            LootSlot updated = itemsInside[i];
                            updated.quantity += toAdd;
                            itemsInside[i] = updated;
                            remaining -= toAdd;
                        }
                    }
                }
            }

            while (remaining > 0 && itemsInside.Count < maxStorageSlots)
            {
                int toAdd = Mathf.Min(remaining, Mathf.Max(1, maxStack));
                itemsInside.Add(new LootSlot(trimmed, toAdd));
                remaining -= toAdd;
            }

            return quantity - remaining;
        }

        /// <summary>
        /// หักไอเทมออกจากช่องตาม index และลบช่องทิ้งหากจำนวนเหลือ 0
        /// </summary>
        public bool RemoveSlotAt(int slotIndex, int quantity)
        {
            if (itemsInside == null || slotIndex < 0 || slotIndex >= itemsInside.Count || quantity <= 0)
            {
                return false;
            }

            LootSlot slot = itemsInside[slotIndex];
            if (slot.quantity <= quantity)
            {
                itemsInside.RemoveAt(slotIndex);
            }
            else
            {
                slot.quantity -= quantity;
                itemsInside[slotIndex] = slot;
            }
            return true;
        }

        private void OnEnable()
        {
            if (!ActiveContainers.Contains(this)) ActiveContainers.Add(this);
        }

        private void OnDisable()
        {
            ActiveContainers.Remove(this);
        }

        private void OnDestroy()
        {
            ActiveContainers.Remove(this);
        }

        private void Start()
        {
            ReinitializeForStage();
        }

        /// <summary>
        /// Resets search status and deterministically rolls fresh stage-seeded loot (used on Start and when
        /// EnvironmentManager recycles a pooled vehicle/container into a new stage).
        /// Uses context-specific thematic loot tables so vehicles drop wiring/metal/fuel, trash/drums drop
        /// crafting scrap (never medicine), rubble drops stone/wood/ceramic, and military/police drop munitions.
        /// </summary>
        public void ReinitializeForStage()
        {
            isSearched = false;
            NormalizeLegacyContainerName();

            if (randomizeLoot)
            {
                // Clear any manual editor items to prevent duplication
                itemsInside.Clear();
                moneyAmount = 0;

                // Setup deterministic seed using map stage seed + coordinate hash to keep rolls consistent on re-entry
                int seed = 0;
                if (WorldMapManager.Instance != null && WorldMapManager.Instance.MapGenerator != null)
                {
                    int x = WorldMapManager.Instance.CurrentPlayerX;
                    int y = WorldMapManager.Instance.CurrentPlayerY;
                    StageData stage = WorldMapManager.Instance.MapGenerator.GetStage(x, y);
                    if (stage != null)
                    {
                        seed = stage.stageSeed;
                    }
                }

                Random.State oldState = Random.state;
                // Add unique coordinate offset so different containers in the same stage get different rolls
                int positionHash = Mathf.RoundToInt(transform.position.x * 100f) ^ Mathf.RoundToInt(transform.position.z * 100f);
                Random.InitState(seed + positionHash + 777);

                // 1. Roll cash (contextual: scrap piles & trash bins rarely have cash; police/vehicles have moderate cash)
                ContextLootCategory category = ResolveContextCategory();
                int cashMax = category == ContextLootCategory.TrashOrDrum || category == ContextLootCategory.RubbleOrBarricade
                    ? Mathf.Min(maxRandomCash, 12)
                    : maxRandomCash;
                moneyAmount = cashMax > minRandomCash ? Random.Range(minRandomCash, cashMax + 1) : minRandomCash;

                // 2. Roll thematic context-specific loot table
                RandomLootEntry[] activeTable = GetContextLootTable(category);
                bool rolledAmmoBox = false;

                for (int i = 0; i < activeTable.Length; i++)
                {
                    RandomLootEntry entry = activeTable[i];
                    if (string.IsNullOrEmpty(entry.itemName)) continue;

                    if (Random.value <= entry.dropProbability)
                    {
                        string itemName = entry.itemName;
                        int qty = Random.Range(entry.minQuantity, entry.maxQuantity + 1);

                        // กล่องกระสุนในรถ/กล่องเก็บของ: สุ่มดรอปเป็นกล่องสุ่ม "Ammo" 1-3 กล่องเท่านั้น (เก็บเข้าตัวแล้วสุ่มชนิดกระสุน 30% ของแม็ก)
                        if (PlayerInventory.IsAmmoDropItem(itemName))
                        {
                            if (rolledAmmoBox) continue;
                            rolledAmmoBox = true;
                            itemName = "Ammo";
                            qty = Random.Range(1, 4); // 1 - 3 กล่องแบบสุ่ม
                        }

                        if (qty > 0)
                        {
                            AddItem(itemName, qty);
                        }
                    }
                }

                // Guarantee at least 1 thematic salvage item so searchable outdoor containers feel rewarding
                if (itemsInside.Count == 0 && activeTable.Length > 0)
                {
                    RandomLootEntry fallback = activeTable[Random.Range(0, Mathf.Min(4, activeTable.Length))];
                    if (!string.IsNullOrEmpty(fallback.itemName))
                    {
                        int qty = Mathf.Max(1, fallback.minQuantity);
                        AddItem(fallback.itemName, qty);
                    }
                }

                Random.state = oldState;
            }

            // หากอยู่ในโหมด Co-op และเพื่อนเคยเปิดรถ/กล่องใบนี้แล้วเก็บของไปก่อนหน้านี้ ให้ใช้สถานะที่ซิงค์ไว้แทน
            TheLastEmpire.Network.NetworkLootManager.Instance?.ApplyCachedStateToContainer(this);
        }

        private enum ContextLootCategory
        {
            CivilianVehicle,
            PoliceVehicle,
            FireTruck,
            TrashOrDrum,
            RubbleOrBarricade,
            MilitaryOrSandbag,
            MedicalContainer,
            FoodContainer,
            IndustrialCabinet
        }

        /// <summary>
        /// Fixes legacy prefabs whose containerName was copy-pasted as "Broken Bike" onto non-bike props.
        /// </summary>
        private void NormalizeLegacyContainerName()
        {
            string goLower = gameObject.name.ToLowerInvariant();
            if (string.Equals(containerName, "Broken Bike", System.StringComparison.OrdinalIgnoreCase))
            {
                if (goLower.Contains("rusty_drum") || goLower.Contains("drum")) containerName = "Rusty Drum Stack";
                else if (goLower.Contains("rubble")) containerName = "Rubble Pile";
                else if (goLower.Contains("concrete_barricade")) containerName = "Concrete Barricade";
                else if (goLower.Contains("barricade")) containerName = "Wooden Barricade";
                else if (goLower.Contains("bus_stop")) containerName = "Ruined Bus Stop";
                else if (goLower.Contains("sandbag")) containerName = "Sandbag Pile";
            }
        }

        private ContextLootCategory ResolveContextCategory()
        {
            string key = (gameObject.name + " " + containerName).ToLowerInvariant();

            if (key.Contains("firetruck") || key.Contains("fire_truck") || key.Contains("fire truck"))
                return ContextLootCategory.FireTruck;
            if (key.Contains("police"))
                return ContextLootCategory.PoliceVehicle;
            if (key.Contains("medical") || key.Contains("clinic") || key.Contains("ambulance") || key.Contains("firstaid"))
                return ContextLootCategory.MedicalContainer;
            if (key.Contains("fridge") || key.Contains("refrigerator") || key.Contains("cooler") || key.Contains("kitchen"))
                return ContextLootCategory.FoodContainer;
            if (key.Contains("sandbag") || key.Contains("military") || key.Contains("armory") || key.Contains("weapon"))
                return ContextLootCategory.MilitaryOrSandbag;
            if (key.Contains("trash") || key.Contains("garbage") || key.Contains("dumpster") || key.Contains("bin") || key.Contains("drum") || key.Contains("barrel"))
                return ContextLootCategory.TrashOrDrum;
            if (key.Contains("rubble") || key.Contains("barricade") || key.Contains("concrete") || key.Contains("bus_stop") || key.Contains("bus stop"))
                return ContextLootCategory.RubbleOrBarricade;
            if (key.Contains("vehicle") || key.Contains("sedan") || key.Contains("van") || key.Contains("truck") || key.Contains("bus") ||
                key.Contains("taxi") || key.Contains("bike") || key.Contains("motorcycle") || key.Contains("scooter"))
                return ContextLootCategory.CivilianVehicle;

            return ContextLootCategory.IndustrialCabinet;
        }

        // Context-specific outdoor loot tables (zero runtime allocation via static arrays)
        private static readonly RandomLootEntry[] LootCivilianVehicle =
        {
            new RandomLootEntry("Torn Copper Wiring", 1, 3, 0.55f),
            new RandomLootEntry("Scrap Metal Plate", 1, 3, 0.52f),
            new RandomLootEntry("Copper Wire Spool", 1, 2, 0.36f),
            new RandomLootEntry("Rubber Strips", 1, 3, 0.38f),
            new RandomLootEntry("Spring Steel Coil", 1, 2, 0.32f),
            new RandomLootEntry("Hydraulic Piston Bolt", 1, 2, 0.28f),
            new RandomLootEntry("Synthetic Machine Oil", 1, 2, 0.28f),
            new RandomLootEntry("Refined Fuel Can", 1, 1, 0.25f),
            new RandomLootEntry("Duct Tape", 1, 2, 0.34f),
            new RandomLootEntry("Scrap Leather", 1, 2, 0.26f),
            new RandomLootEntry("Basic Logic Chip", 1, 1, 0.18f),
            new RandomLootEntry("Nostalgic Cassette Tape", 1, 1, 0.16f),
            new RandomLootEntry("Water Bottle", 1, 2, 0.22f)
        };

        private static readonly RandomLootEntry[] LootPoliceVehicle =
        {
            new RandomLootEntry("Ammo", 1, 3, 0.72f),
            new RandomLootEntry("Torn Copper Wiring", 1, 2, 0.42f),
            new RandomLootEntry("Scrap Metal Plate", 1, 2, 0.40f),
            new RandomLootEntry("Duct Tape", 1, 2, 0.35f),
            new RandomLootEntry("Bandage", 1, 2, 0.32f),
            new RandomLootEntry("Signal Flare", 1, 2, 0.26f),
            new RandomLootEntry("UV Flashbang", 1, 2, 0.22f),
            new RandomLootEntry("Spring Steel Coil", 1, 2, 0.24f),
            new RandomLootEntry("Tactical Flashlight", 1, 1, 0.14f),
            new RandomLootEntry("Pistol", 1, 1, 0.10f),
            new RandomLootEntry("Shotgun", 1, 1, 0.08f)
        };

        private static readonly RandomLootEntry[] LootFireTruck =
        {
            new RandomLootEntry("Water Bottle", 1, 3, 0.65f),
            new RandomLootEntry("Scrap Steel Pipe", 1, 3, 0.55f),
            new RandomLootEntry("Sturdy Rope", 1, 2, 0.48f),
            new RandomLootEntry("Rubber Strips", 1, 3, 0.42f),
            new RandomLootEntry("Refined Fuel Can", 1, 2, 0.38f),
            new RandomLootEntry("Gas Canister", 1, 2, 0.32f),
            new RandomLootEntry("First Aid Kit", 1, 1, 0.35f),
            new RandomLootEntry("Bandage", 1, 3, 0.45f),
            new RandomLootEntry("Fire Axe", 1, 1, 0.22f)
        };

        // Trash bins & rusty drums drop ONLY crafting scrap/materials — NEVER medicine or weapons
        private static readonly RandomLootEntry[] LootTrashOrDrum =
        {
            new RandomLootEntry("Scrap Metal Plate", 1, 3, 0.55f),
            new RandomLootEntry("Clean Glass Bottle", 1, 3, 0.52f),
            new RandomLootEntry("Plant Fiber", 1, 3, 0.42f),
            new RandomLootEntry("Rubber Strips", 1, 2, 0.38f),
            new RandomLootEntry("Ceramic Shard", 1, 3, 0.38f),
            new RandomLootEntry("Charcoal Lump", 1, 3, 0.35f),
            new RandomLootEntry("Duct Tape", 1, 2, 0.34f),
            new RandomLootEntry("Industrial Glue", 1, 2, 0.32f),
            new RandomLootEntry("Hardened Resin", 1, 2, 0.28f),
            new RandomLootEntry("Sulfur Powder", 1, 2, 0.28f),
            new RandomLootEntry("Box of Nails", 1, 3, 0.32f),
            new RandomLootEntry("Refined Fuel Can", 1, 1, 0.22f),
            new RandomLootEntry("Gas Canister", 1, 1, 0.16f)
        };

        // Rubble piles, concrete barricades, bus stops drop stone/wood/pipe/ceramic/fiber — NEVER medicine
        private static readonly RandomLootEntry[] LootRubbleOrBarricade =
        {
            new RandomLootEntry("Rough Stone", 2, 4, 0.68f),
            new RandomLootEntry("Wood Log", 1, 3, 0.55f),
            new RandomLootEntry("Ceramic Shard", 1, 3, 0.48f),
            new RandomLootEntry("Plant Fiber", 1, 4, 0.46f),
            new RandomLootEntry("Scrap Steel Pipe", 1, 2, 0.40f),
            new RandomLootEntry("Box of Nails", 1, 3, 0.42f),
            new RandomLootEntry("Sturdy Rope", 1, 2, 0.34f),
            new RandomLootEntry("Charcoal Lump", 1, 3, 0.32f),
            new RandomLootEntry("Scrap Metal Plate", 1, 2, 0.35f),
            new RandomLootEntry("Hardened Resin", 1, 2, 0.24f)
        };

        private static readonly RandomLootEntry[] LootMilitaryOrSandbag =
        {
            new RandomLootEntry("Ammo", 1, 3, 0.78f),
            new RandomLootEntry("Gunpowder Mix", 1, 3, 0.48f),
            new RandomLootEntry("Sulfur Powder", 1, 2, 0.36f),
            new RandomLootEntry("Scrap Metal Plate", 1, 3, 0.40f),
            new RandomLootEntry("Spring Steel Coil", 1, 2, 0.30f),
            new RandomLootEntry("Grenade", 1, 2, 0.26f),
            new RandomLootEntry("Signal Flare", 1, 2, 0.28f),
            new RandomLootEntry("UV Flashbang", 1, 2, 0.22f),
            new RandomLootEntry("Reinforced Titanium Plate", 1, 1, 0.18f),
            new RandomLootEntry("Bandage", 1, 2, 0.25f)
        };

        private static readonly RandomLootEntry[] LootMedicalContainer =
        {
            new RandomLootEntry("Bandage", 1, 3, 0.68f),
            new RandomLootEntry("First Aid Kit", 1, 2, 0.45f),
            new RandomLootEntry("Potion", 1, 2, 0.40f),
            new RandomLootEntry("Adrenaline Shot", 1, 1, 0.26f),
            new RandomLootEntry("Anti-Panic Sedatives", 1, 2, 0.30f),
            new RandomLootEntry("Clean Water Filter", 1, 1, 0.22f)
        };

        private static readonly RandomLootEntry[] LootFoodContainer =
        {
            new RandomLootEntry("Canned Food", 1, 2, 0.58f),
            new RandomLootEntry("Water Bottle", 1, 3, 0.55f),
            new RandomLootEntry("Bread", 1, 2, 0.45f),
            new RandomLootEntry("Energy Bar", 1, 3, 0.42f),
            new RandomLootEntry("Hot Black Coffee", 1, 2, 0.30f),
            new RandomLootEntry("Herbal Calming Tea", 1, 2, 0.26f)
        };

        private static readonly RandomLootEntry[] LootIndustrialCabinet =
        {
            new RandomLootEntry("Copper Wire Spool", 1, 3, 0.52f),
            new RandomLootEntry("Torn Copper Wiring", 1, 3, 0.50f),
            new RandomLootEntry("Scrap Metal Plate", 1, 3, 0.55f),
            new RandomLootEntry("Scrap Steel Pipe", 1, 2, 0.42f),
            new RandomLootEntry("Box of Nails", 1, 3, 0.42f),
            new RandomLootEntry("Spring Steel Coil", 1, 2, 0.36f),
            new RandomLootEntry("Industrial Glue", 1, 2, 0.36f),
            new RandomLootEntry("Duct Tape", 1, 2, 0.38f),
            new RandomLootEntry("Hardened Resin", 1, 2, 0.30f),
            new RandomLootEntry("Rubber Strips", 1, 2, 0.30f),
            new RandomLootEntry("Basic Logic Chip", 1, 1, 0.22f)
        };

        private static RandomLootEntry[] GetContextLootTable(ContextLootCategory category)
        {
            return category switch
            {
                ContextLootCategory.CivilianVehicle => LootCivilianVehicle,
                ContextLootCategory.PoliceVehicle => LootPoliceVehicle,
                ContextLootCategory.FireTruck => LootFireTruck,
                ContextLootCategory.TrashOrDrum => LootTrashOrDrum,
                ContextLootCategory.RubbleOrBarricade => LootRubbleOrBarricade,
                ContextLootCategory.MilitaryOrSandbag => LootMilitaryOrSandbag,
                ContextLootCategory.MedicalContainer => LootMedicalContainer,
                ContextLootCategory.FoodContainer => LootFoodContainer,
                _ => LootIndustrialCabinet
            };
        }

        private void OnDrawGizmosSelected()
        {
            // Draw a yellow sphere indicating the interactable range in the editor
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, interactionRadius);
        }
    }
}
