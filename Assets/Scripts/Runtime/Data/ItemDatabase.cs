using UnityEngine;
using System.Collections.Generic;

namespace TheLastEmpire
{
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "TheLastEmpire/Item Database")]
    public class ItemDatabase : ScriptableObject
    {
        private static ItemDatabase _instance;
        public static ItemDatabase Instance
        {
            get
            {
                if (_instance == null)
                {
                    // Attempt to load from Addressables (exact path) with fallback
                    _instance = AddressableManager.LoadAsset<ItemDatabase>("Database/ItemDatabase");
                    if (_instance == null)
                    {
                        _instance = AddressableManager.LoadAsset<ItemDatabase>("ItemDatabase");
                    }
                    if (_instance == null)
                    {
                        // Fallback: search anywhere in Resources folders
                        ItemDatabase[] databases = Resources.LoadAll<ItemDatabase>("");
                        if (databases.Length > 0)
                        {
                            _instance = databases[0];
                        }
                    }
                    if (_instance == null)
                    {
                        // Fallback search in memory
                        ItemDatabase[] databases = Resources.FindObjectsOfTypeAll<ItemDatabase>();
                        if (databases.Length > 0)
                        {
                            _instance = databases[0];
                        }
                    }
                }
                return _instance;
            }
        }

        [Header("Global Database Registry")]
        public List<ItemData> allItems = new List<ItemData>();

        private static readonly Dictionary<string, string> ItemAliases = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "Medium Ammo", "Rifle Ammo" },
            { "Rifle Ammo", "Medium Ammo" },
            { "Light Ammo", "Pistol Ammo" },
            { "Pistol Ammo", "Light Ammo" },
            { "Shotgun Ammo", "Ammo" },
            { "Ammo", "Shotgun Ammo" },
            { "Heavy Ammo", "Fuel Ammo" },
            { "Fuel Ammo", "Gas Canister" },
            { "Gas Canister", "Fuel Ammo" },
            { "Gas", "Gas Canister" },
            { "Crossbow Bolt", "Bolts" },
            { "Bolt", "Bolts" },
            { "Water", "Water Bottle" },
            { "Bottled Water", "Water Bottle" },
            { "Clean Water", "Water Bottle" },
            { "ITEM0091_WaterBottle", "Water Bottle" },
            { "Medkit", "First Aid Kit" },
            { "Med Kit", "First Aid Kit" }
        };

        // Fast O(1) zero-GC lookup cache (caches both hits and misses so hot loops never scan allItems or Resources.LoadAll!)
        [System.NonSerialized] private Dictionary<string, ItemData> _lookupCache;
        [System.NonSerialized] private IList<ItemData> _fallbackLoadedItems;
        [System.NonSerialized] private bool _fallbackLoaded;

        private void OnEnable()
        {
            InvalidateLookupCache();
        }

        private void OnValidate()
        {
            InvalidateLookupCache();
        }

        public void InvalidateLookupCache()
        {
            _lookupCache?.Clear();
            _fallbackLoadedItems = null;
            _fallbackLoaded = false;
        }

        /// <summary>
        /// Retrieves an ItemData definition by name (case-insensitive, trimmed, and alias-aware).
        /// Uses an O(1) Dictionary cache for zero-GC runtime lookups.
        /// </summary>
        public ItemData GetItemByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            if (_lookupCache == null)
            {
                _lookupCache = new Dictionary<string, ItemData>(System.StringComparer.OrdinalIgnoreCase);
            }

            if (_lookupCache.TryGetValue(name, out ItemData cached))
            {
                return cached;
            }

            string trimmed = name.Trim();
            if (trimmed.Length != name.Length && _lookupCache.TryGetValue(trimmed, out cached))
            {
                _lookupCache[name] = cached;
                return cached;
            }

            // 1. Direct search
            ItemData item = FindItemInternal(trimmed);

            // 2. Alias search (e.g. "Medium Ammo" -> "Rifle Ammo", "Light Ammo" -> "Pistol Ammo")
            if (item == null && ItemAliases.TryGetValue(trimmed, out string alias) && !string.IsNullOrEmpty(alias))
            {
                item = FindItemInternal(alias);
            }

            _lookupCache[trimmed] = item;
            if (trimmed.Length != name.Length)
            {
                _lookupCache[name] = item;
            }
            return item;
        }

        private ItemData FindItemInternal(string targetName)
        {
            if (string.IsNullOrEmpty(targetName)) return null;
            string cleanTarget = targetName.Replace(" ", "").Replace("_", "").ToLowerInvariant();

            for (int i = 0; i < allItems.Count; i++)
            {
                ItemData item = allItems[i];
                if (item == null) continue;

                // Match explicit itemName
                if (!string.IsNullOrEmpty(item.itemName))
                {
                    if (string.Equals(item.itemName.Trim(), targetName, System.StringComparison.OrdinalIgnoreCase))
                        return item;

                    string cleanItemName = item.itemName.Replace(" ", "").Replace("_", "").ToLowerInvariant();
                    if (cleanItemName == cleanTarget)
                        return item;
                }

                // Match asset name (e.g. ITEM0011_RifleAmmo)
                if (item.name.IndexOf(targetName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return item;

                string cleanAssetName = item.name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
                if (cleanAssetName.Contains(cleanTarget) || cleanTarget.Contains(cleanAssetName))
                    return item;
            }

            // Fallback dynamic load: load ONCE and cache so repeated misses never stall the main thread
            if (!_fallbackLoaded)
            {
                _fallbackLoaded = true;
                _fallbackLoadedItems = AddressableManager.LoadAssetsByLabel<ItemData>("ItemData");
                if (_fallbackLoadedItems == null || _fallbackLoadedItems.Count == 0)
                {
                    _fallbackLoadedItems = Resources.LoadAll<ItemData>("");
                }
            }

            if (_fallbackLoadedItems != null)
            {
                for (int i = 0; i < _fallbackLoadedItems.Count; i++)
                {
                    ItemData item = _fallbackLoadedItems[i];
                    if (item == null) continue;

                    if (!string.IsNullOrEmpty(item.itemName))
                    {
                        if (string.Equals(item.itemName.Trim(), targetName, System.StringComparison.OrdinalIgnoreCase))
                            return item;

                        string cleanItemName = item.itemName.Replace(" ", "").Replace("_", "").ToLowerInvariant();
                        if (cleanItemName == cleanTarget)
                            return item;
                    }

                    if (item.name.IndexOf(targetName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return item;
                }
            }

            return null;
        }
    }
}

