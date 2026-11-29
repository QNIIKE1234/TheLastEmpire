using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    [CreateAssetMenu(fileName = "NPCDatabase", menuName = "The Last Empire/NPC Database")]
    public class NPCDatabase : ScriptableObject
    {
        private static NPCDatabase _instance;
        public static NPCDatabase Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = AddressableManager.LoadAsset<NPCDatabase>("Database/NPCDatabase");
                    if (_instance == null)
                    {
                        _instance = AddressableManager.LoadAsset<NPCDatabase>("NPCDatabase");
                    }
                    if (_instance == null)
                    {
                        NPCDatabase[] databases = Resources.FindObjectsOfTypeAll<NPCDatabase>();
                        if (databases != null && databases.Length > 0)
                        {
                            _instance = databases[0];
                        }
                    }
                    if (_instance == null)
                    {
                        var all = Resources.LoadAll<NPCDatabase>("");
                        if (all != null && all.Length > 0)
                        {
                            _instance = all[0];
                        }
                    }
                }
                return _instance;
            }
        }

        [Header("Registered NPCs")]
        public List<NPCDataSO> npcs = new List<NPCDataSO>();

        public NPCDataSO GetNPCById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            if (npcs != null)
            {
                NPCDataSO match = npcs.Find(n => n != null && string.Equals(n.npcId, id, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match;
            }

            // Runtime fallback: scan loaded NPCDataSO instances in memory
            NPCDataSO[] loaded = Resources.FindObjectsOfTypeAll<NPCDataSO>();
            if (loaded != null)
            {
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] != null && string.Equals(loaded[i].npcId, id, StringComparison.OrdinalIgnoreCase))
                    {
                        return loaded[i];
                    }
                }
            }

#if UNITY_EDITOR
            // Editor fallback: locate NPCDataSO directly from AssetDatabase even before Addressables rebuild
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:NPCDataSO");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                NPCDataSO asset = UnityEditor.AssetDatabase.LoadAssetAtPath<NPCDataSO>(path);
                if (asset != null && string.Equals(asset.npcId, id, StringComparison.OrdinalIgnoreCase))
                {
                    if (npcs != null && !npcs.Contains(asset))
                    {
                        npcs.Add(asset);
                    }
                    return asset;
                }
            }
#endif

            return null;
        }

        public NPCDataSO GetDefaultMerchant()
        {
            NPCDataSO merchant = GetNPCById("merchant_zack");
            if (merchant != null) return merchant;
            if (npcs != null)
            {
                return npcs.Find(n => n != null && n.npcType == NPCType.Shop);
            }
            return null;
        }

        public List<NPCDataSO> GetNPCsByType(NPCType type)
        {
            List<NPCDataSO> list = new List<NPCDataSO>();
            if (npcs == null) return list;
            foreach (var n in npcs)
            {
                if (n != null && n.npcType == type)
                {
                    list.Add(n);
                }
            }
            return list;
        }
    }
}

