using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    /// <summary>
    /// BuildingManager — ผู้จัดการส่วนกลางของระบบสิ่งปลูกสร้างทั้งหมด
    /// ควบคุม:
    /// - ทะเบียน BuildingData ทั้งหมดในโปรเจกต์
    /// - การค้นหา BuildingData ตามสูตรคราฟต์หรือชื่อ
    /// - การติดตามสิ่งปลูกสร้างที่วางอยู่ในฉากทั้งหมด
    /// - AutoInitialize ให้ระบบพร้อมใช้งานเสมอ
    /// </summary>
    public class BuildingManager : MonoBehaviour
    {
        private static BuildingManager _instance;
        public static BuildingManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = UnityEngine.Object.FindFirstObjectByType<BuildingManager>();
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Building Database")]
        [Tooltip("รายการ BuildingData ทั้งหมดที่รองรับในเกม")]
        [SerializeField] private List<BuildingData> allBuildings = new List<BuildingData>();

        private readonly List<BuildingObject> _activeBuildings = new List<BuildingObject>();
        private Transform _buildingsContainer;

        public IReadOnlyList<BuildingObject> ActiveBuildings => _activeBuildings;

        public Transform BuildingsContainer
        {
            get
            {
                if (_buildingsContainer == null)
                {
                    GameObject go = new GameObject("[PlacedBuildings]");
                    _buildingsContainer = go.transform;
                }
                return _buildingsContainer;
            }
        }

        private void OnEnable()
        {
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged += HandleStageChanged;
            }
        }

        private void OnDisable()
        {
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= HandleStageChanged;
            }
        }

        private void Start()
        {
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= HandleStageChanged;
                WorldMapManager.Instance.OnStageChanged += HandleStageChanged;
                HandleStageChanged(WorldMapManager.Instance.CurrentPlayerX, WorldMapManager.Instance.CurrentPlayerY);
            }

            TheLastEmpire.Network.NetworkBuildingSyncManager.Instance?.FlushPendingRemoteBuildings();
        }

        /// <summary>
        /// เมื่อผู้เล่นย้ายแมพ / สลับ Stage หรือเข้า-ออกตึก/เปลี่ยนชั้น:
        /// กรองแสดงเฉพาะสิ่งปลูกสร้างของ Stage และ InteriorId ปัจจุบัน และซ่อนชิ้นที่อยู่คนละที่
        /// </summary>
        public void HandleStageChanged(int stageX, int stageY)
        {
            RefreshBuildingVisibility(stageX, stageY, BuildingInteriorManager.CurrentInteriorId);
        }

        public void RefreshBuildingVisibility(int stageX, int stageY, int interiorId)
        {
            for (int i = _activeBuildings.Count - 1; i >= 0; i--)
            {
                BuildingObject b = _activeBuildings[i];
                if (b == null)
                {
                    _activeBuildings.RemoveAt(i);
                    continue;
                }

                bool isCurrentLocation = (b.StageX == stageX && b.StageY == stageY && b.InteriorId == interiorId);
                if (b.gameObject.activeSelf != isCurrentLocation)
                {
                    b.gameObject.SetActive(isCurrentLocation);
                }
            }
        }

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
            }
            else if (_instance != this)
            {
                Debug.LogWarning($"[BuildingManager] Multiple BuildingManager instances detected. Keeping existing instance: {_instance.gameObject.name}");
                Destroy(this);
                return;
            }

            EnsureBuildingPlacerAttached();
            LoadDefaultBuildingDataIfEmpty();
        }

        private void EnsureBuildingPlacerAttached()
        {
            if (GetComponent<BuildingPlacer>() == null)
            {
                gameObject.AddComponent<BuildingPlacer>();
            }
        }

        public void RegisterBuildingData(BuildingData data)
        {
            if (data != null && !allBuildings.Contains(data))
            {
                allBuildings.Add(data);
            }
        }

        private static bool IsLegacyAliasBuildingId(string buildingId)
        {
            return string.Equals(buildingId, "BUILD0001_Campfire", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(buildingId, "BUILD0002_WoodenSpikeBarricade", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(buildingId, "BUILD0003_WoodenStorageCrate", StringComparison.OrdinalIgnoreCase);
        }

        public BuildingData GetBuildingDataByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (allBuildings == null || allBuildings.Count < 45)
            {
                LoadDefaultBuildingDataIfEmpty();
            }

            BuildingData legacyMatch = null;
            foreach (var b in allBuildings)
            {
                if (b == null) continue;
                if (string.Equals(b.buildingName, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(b.buildingId, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsLegacyAliasBuildingId(b.buildingId) || string.Equals(b.buildingId, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return b;
                    }
                    if (legacyMatch == null) legacyMatch = b;
                }
            }
            return legacyMatch;
        }

        public BuildingData GetBuildingDataForRecipe(CraftingRecipe recipe)
        {
            if (recipe == null) return null;
            if (allBuildings == null || allBuildings.Count < 45)
            {
                LoadDefaultBuildingDataIfEmpty();
            }

            // 1. ค้นหาตามชื่อตรงกัน หรือรหัสสูตรคราฟต์ (ให้สิทธิ์ไฟล์หลัก BUILD0001..BUILD0023 ก่อนไฟล์ Legacy Alias)
            BuildingData legacyMatch = null;
            foreach (var b in allBuildings)
            {
                if (b == null) continue;
                if (string.Equals(b.buildingName, recipe.recipeName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(b.buildingId, recipe.recipeId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(b.buildingName, recipe.ResolvedResultName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsLegacyAliasBuildingId(b.buildingId))
                    {
                        return b;
                    }
                    if (legacyMatch == null) legacyMatch = b;
                }
            }
            if (legacyMatch != null) return legacyMatch;

            // หากยังไม่เจอ ลองโหลด BuildingData ทั้งหมดซ้ำอีกครั้งเผื่อเพิ่งถูกเพิ่มเข้ามา
            LoadDefaultBuildingDataIfEmpty();
            foreach (var b in allBuildings)
            {
                if (b == null) continue;
                if (string.Equals(b.buildingName, recipe.recipeName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(b.buildingId, recipe.recipeId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(b.buildingName, recipe.ResolvedResultName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsLegacyAliasBuildingId(b.buildingId))
                    {
                        return b;
                    }
                    if (legacyMatch == null) legacyMatch = b;
                }
            }
            if (legacyMatch != null) return legacyMatch;

            // 2. ถ้าเป็นหมวดหมู่ Building หรือ Defense แต่ยังไม่มี BuildingData ให้สร้าง Fallback BuildingData อัตโนมัติทันที
            if (recipe.category == CraftingCategory.Building || recipe.category == CraftingCategory.Defense)
            {
                BuildingData fallback = CreateFallbackBuildingData(recipe);
                allBuildings.Add(fallback);
                return fallback;
            }

            return null;
        }

        private BuildingData CreateFallbackBuildingData(CraftingRecipe recipe)
        {
            BuildingData data = ScriptableObject.CreateInstance<BuildingData>();
            data.buildingId = !string.IsNullOrEmpty(recipe.recipeId) ? recipe.recipeId : $"BUILD_{recipe.recipeName.Replace(" ", "")}";
            data.buildingName = recipe.recipeName;
            data.category = recipe.category;
            data.description = recipe.description;
            data.CopyFromRecipe(recipe);

            string rName = recipe.recipeName.ToLowerInvariant();
            Vector3 size = new Vector3(2f, 1.5f, 2f);
            if (rName.Contains("floor") || rName.Contains("foundation"))
            {
                size = new Vector3(3f, 0.25f, 3f);
            }
            else if (rName.Contains("wall") || rName.Contains("door") || rName.Contains("window"))
            {
                size = new Vector3(3f, 2.5f, 0.4f);
            }
            else if (rName.Contains("barricade"))
            {
                size = new Vector3(2.5f, 1.2f, 0.8f);
            }

            data.footprintSize = size;
            data.maxHealth = 300f;
            data.buildRange = 6.5f;

            GameObject fallbackObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackObj.name = $"Prefab_{data.buildingName}";
            fallbackObj.transform.localScale = size;
            fallbackObj.AddComponent<BuildingObject>();
            fallbackObj.SetActive(false);
            DontDestroyOnLoad(fallbackObj);

            data.prefab = fallbackObj;
            return data;
        }

        public bool HasBuildingForRecipe(CraftingRecipe recipe)
        {
            return GetBuildingDataForRecipe(recipe) != null;
        }

        public void TrackBuilding(BuildingObject building)
        {
            if (building != null && !_activeBuildings.Contains(building))
            {
                _activeBuildings.Add(building);

                if (WorldMapManager.Instance != null)
                {
                    bool isCurrentLocation = (building.StageX == WorldMapManager.Instance.CurrentPlayerX && 
                                              building.StageY == WorldMapManager.Instance.CurrentPlayerY &&
                                              building.InteriorId == BuildingInteriorManager.CurrentInteriorId);
                    if (building.gameObject.activeSelf != isCurrentLocation)
                    {
                        building.gameObject.SetActive(isCurrentLocation);
                    }
                }
            }
        }

        public void UntrackBuilding(BuildingObject building)
        {
            if (building != null)
            {
                _activeBuildings.Remove(building);
            }
        }

        /// <summary>
        /// ทำลายและล้างสิ่งปลูกสร้างทั้งหมดที่วางไว้ในรอบก่อนหน้า (ใช้ตอน Retry / เริ่มเกมใหม่)
        /// </summary>
        public void ClearAllBuildings()
        {
            for (int i = _activeBuildings.Count - 1; i >= 0; i--)
            {
                BuildingObject b = _activeBuildings[i];
                if (b != null && b.gameObject != null)
                {
                    Destroy(b.gameObject);
                }
            }
            _activeBuildings.Clear();

            if (_buildingsContainer != null)
            {
                Destroy(_buildingsContainer.gameObject);
                _buildingsContainer = null;
            }
        }

        private void LoadDefaultBuildingDataIfEmpty()
        {
            if (allBuildings == null)
            {
                allBuildings = new List<BuildingData>();
            }
            allBuildings.RemoveAll(b => b == null);

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:BuildingData");
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                BuildingData bd = UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingData>(path);
                if (bd != null && !allBuildings.Contains(bd))
                {
                    allBuildings.Add(bd);
                }
            }
#endif
            if (allBuildings.Count < 45)
            {
                IList<BuildingData> addrList = AddressableManager.LoadAssetsByLabel<BuildingData>("BuildingData");
                if (addrList != null && addrList.Count > 0)
                {
                    foreach (var bd in addrList)
                    {
                        if (bd != null && !allBuildings.Contains(bd))
                        {
                            allBuildings.Add(bd);
                        }
                    }
                }
            }

            if (allBuildings.Count < 45)
            {
                BuildingData[] loaded = Resources.LoadAll<BuildingData>("");
                if (loaded != null && loaded.Length > 0)
                {
                    foreach (var bd in loaded)
                    {
                        if (bd != null && !allBuildings.Contains(bd))
                        {
                            allBuildings.Add(bd);
                        }
                    }
                }
            }
        }
    }
}

