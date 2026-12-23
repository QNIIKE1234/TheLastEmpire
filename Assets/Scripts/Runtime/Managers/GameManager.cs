using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    public partial class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [System.Flags]
        public enum BiomeGroup
        {
            None = 0,
            UrbanRuins = 1 << 0,
            Highways = 1 << 1,
            OvergrownForests = 1 << 2,
            Highlands = 1 << 3,
            Waterways = 1 << 4,
            SuburbanVillages = 1 << 5,
            SpecialEvent = 1 << 6,
            All = ~0
        }

        [System.Serializable]
        public struct BiomeSpawnConfig
        {
            [Tooltip("Select one or more biomes where this enemy type can spawn (Flags dropdown).")]
            public BiomeGroup biomes;
            public GameObject enemyPrefab;
            public string poolKey;
        }

        [Header("Procedural Spawning Configurations")]
        [SerializeField] private List<BiomeSpawnConfig> spawnConfigs;

        [Header("Default Fallback Spawner (Spawns on unconfigured biomes)")]
        [SerializeField] private GameObject defaultEnemyPrefab;
        [SerializeField] private string defaultPoolKey;

        [Header("Item Drop Prefabs")]
        [SerializeField] private CollectibleItem itemDropPrefab;
        [SerializeField] private CollectibleItem moneyDropPrefab;

        private List<GameObject> _activeEnemies = new List<GameObject>();
        private readonly HashSet<int> _usedSectorIndices = new HashSet<int>();
        private StageData _currentStage;
        private int _totalEnemiesDefeated = 0;

        public int TotalEnemiesDefeated => _totalEnemiesDefeated;
        public void RegisterEnemyKilled()
        {
            _totalEnemiesDefeated++;
            TutorialManager.NotifyEvent("PlayerDefeatedEnemy");
            TheLastEmpire.Network.NetworkEnemyBridge.Instance?.NotifyClientSoloEnemyKilled();
        }

        public void ResetRunCounters()
        {
            _totalEnemiesDefeated = 0;
            _currentStage = null;
            _activeEnemies.Clear();
            _usedSectorIndices.Clear();
            _activeNPC = null;
            _activeNPCs.Clear();
        }

        /// <summary>
        /// ล้างสถานะทั้งหมดที่ค้างข้ามฉาก (DontDestroyOnLoad / Static) เมื่อกด Retry หรือกลับหน้าหลัก
        /// ให้เริ่มเกมรอบใหม่สะอาดหมดจด 100% (Artifact, Inventory, QuickSlots, สิ่งปลูกสร้าง, อากาศ, อีเวนต์, บอส, ชีต, UI)
        /// </summary>
        public static void ResetAllGameplayStateForRetry(bool clearPendingNetworkTime = true)
        {
            Time.timeScale = 1f;
            MainMenuManager.ShouldLoadSave = false;
            PlayerController.ClearParryFeedbackDedupCache();
            if (Instance != null)
            {
                Instance._lastInitializedSceneHandle = -1;
            }

            // 1. ล้าง Artifact ที่ติดตั้งบนอาวุธทุกชิ้นทั้งหมด
            WeaponArtifactManager.ClearAll();

            // 2. ล้างค่า Cheat / Debug static flags ที่ค้างอยู่
            CraftingDatabase.IsFreeCraft = false;
            CraftingDatabase.UnlockLegendaryArtifactCraft = false;
            ShopUI.SetGlobalFreeShop(false);
            if (CraftController.Instance != null)
            {
                CraftController.Instance.FreeCraftMode = false;
            }

            // 3. ล้าง Inventory & QuickSlots ของผู้เล่นปัจจุบัน
            if (PlayerController.Instance != null)
            {
                PlayerInventory inv = PlayerController.Instance.GetComponent<PlayerInventory>();
                if (inv != null) inv.ClearInventory();
            }
            if (QuickSlotController.Instance != null)
            {
                QuickSlotController.Instance.ClearSavedSlotsOnGameStart();
            }

            // 4. ปิดหน้าต่าง Persistent UI / PopUps ทั้งหมดที่อาจเปิดค้างอยู่
            PopUpManager.Instance?.ClearAllPopUps();
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) InventoryUI.Instance.CloseInventory();
            if (ShopUI.Instance != null && ShopUI.Instance.IsOpen) ShopUI.Instance.CloseShop();
            if (LootUI.HasInstance)
            {
                LootUI.Instance.Close();
                LootUI.Instance.HidePrompt();
                LootUI.Instance.HideDialogHint();
            }
            if (WeaponUpgradeUI.HasInstance && WeaponUpgradeUI.Instance.IsOpen) WeaponUpgradeUI.Instance.Close();
            if (GuideBookUI.HasInstance) GuideBookUI.Instance.CloseImmediate();
            if (TheLastEmpire.UI.DialogueUI.HasInstance && TheLastEmpire.UI.DialogueUI.Instance.IsDialogueActive)
            {
                TheLastEmpire.UI.DialogueUI.Instance.ClosePopUp();
            }
            if (BuildingPlacer.Instance != null && BuildingPlacer.Instance.IsInBuildMode)
            {
                BuildingPlacer.Instance.CancelPlacement();
            }

            // 5. ล้างเอฟเฟกต์กลางคืน (NVG, ไฟฉาย, ตะเกียง, พลุ), คราบเลือดบนพื้น และสภาพอากาศ
            StylizedBloodVfx.ClearAllActive();
            NightCombatItemManager.Instance?.ResetAllNightCombatEffects();
            if (NightDarknessController.Instance != null)
            {
                NightDarknessController.Instance.SetTorchLight(false);
                NightDarknessController.Instance.InteriorOverrideActive = false;
            }
            WeatherManager.Instance?.ResetWeatherForNewRun();

            // 6. ล้างสิ่งปลูกสร้างที่วางไว้, ความจำภายในตึก, อีเวนต์ด่าน, และบอสต่างดาว
            BuildingManager.Instance?.ClearAllBuildings();
            BuildingInteriorManager.Instance?.ClearMatchCache();
            RandomStageEventManager.Instance?.CleanupActiveEvent();
            RoamingAlienBossManager.Instance?.ResetAlienBossFull();

            // 7. รีเซ็ตเวลากลางวัน/กลางคืนและตัวนับศัตรูของ GameManager
            if (clearPendingNetworkTime)
            {
                DayNightManager.ClearPendingNetworkTimeSync();
            }
            DayNightManager.Instance?.ResetDayCount();
            AtmosphericLightingController.Instance?.UpdateViceCityPostProcessingAndShaders(immediate: true);
            Instance?.ResetRunCounters();
        }

        public GameObject DefaultEnemyPrefab => defaultEnemyPrefab;
        public string DefaultPoolKey => defaultPoolKey;
        public CollectibleItem ItemDropPrefab => itemDropPrefab;
        public CollectibleItem MoneyDropPrefab => moneyDropPrefab;
        public List<GameObject> ActiveEnemies => _activeEnemies;

        [Header("NPC Spawning Settings")]
        [SerializeField] private GameObject npcPrefab;
        public GameObject NPCPrefab => npcPrefab;
        private GameObject _activeNPC;
        private readonly List<GameObject> _activeNPCs = new List<GameObject>();

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);

                if (StageTemplateManager.Instance == null)
                {
                    GameObject stmObj = new GameObject("StageTemplateManager");
                    stmObj.AddComponent<StageTemplateManager>();
                    DontDestroyOnLoad(stmObj);
                }

                if (RandomStageEventManager.Instance == null)
                {
                    GameObject rsemObj = new GameObject("RandomStageEventManager");
                    rsemObj.AddComponent<RandomStageEventManager>();
                    DontDestroyOnLoad(rsemObj);
                }
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private int _lastInitializedSceneHandle = -1;

        private static bool IsGameplaySceneName(string sceneName)
        {
            return string.Equals(sceneName, "Gameplay_3D", System.StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(sceneName, "Gameplay", System.StringComparison.OrdinalIgnoreCase);
        }

        private void ClearActiveNPCsInScene(bool destroyLiveObjects)
        {
            if (destroyLiveObjects)
            {
                for (int i = 0; i < _activeNPCs.Count; i++)
                {
                    if (_activeNPCs[i] != null) Destroy(_activeNPCs[i]);
                }
                if (_activeNPC != null)
                {
                    Destroy(_activeNPC);
                }

                // Safety sweep: also destroy any orphaned stage NPCs in the active scene not tracked in _activeNPCs
                UnityEngine.SceneManagement.Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                NPCController[] sceneNpcs = Object.FindObjectsByType<NPCController>(FindObjectsSortMode.None);
                for (int i = 0; i < sceneNpcs.Length; i++)
                {
                    if (sceneNpcs[i] != null && sceneNpcs[i].gameObject.scene == activeScene)
                    {
                        Destroy(sceneNpcs[i].gameObject);
                    }
                }
            }

            _activeNPCs.Clear();
            _activeNPC = null;
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (!IsGameplaySceneName(scene.name))
            {
                _currentStage = null;
                _activeEnemies.Clear();
                _usedSectorIndices.Clear();
                ClearActiveNPCsInScene(destroyLiveObjects: false);
                _lastInitializedSceneHandle = -1;
                return;
            }

            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= OnPlayerEnteredNewStage;
                WorldMapManager.Instance.OnStageChanged += OnPlayerEnteredNewStage;
            }

            if (DayNightManager.Instance != null)
            {
                DayNightManager.Instance.OnTimePhaseChanged -= OnTimePhaseChanged;
                DayNightManager.Instance.OnTimePhaseChanged += OnTimePhaseChanged;
            }

            // If another DontDestroyOnLoad sceneLoaded listener (e.g. EmpireNetworkManager -> NetworkStageSyncManager
            // on Co-op rejoin) already initialized this exact scene, do NOT wipe _activeNPCs or spawn a second copy!
            if (_lastInitializedSceneHandle == scene.handle && _currentStage != null)
            {
                return;
            }

            // Clear any active enemies and stale references from the previous scene
            _currentStage = null;
            _activeEnemies.Clear();
            _usedSectorIndices.Clear();
            ClearActiveNPCsInScene(destroyLiveObjects: true);

            // Trigger local stage content setup ONLY if WorldMapManager has initialized the current run's world
            // (prevents spawning stale serialized gridData from disk before Host/Match WorldSeed is applied)
            if (WorldMapManager.Instance != null &&
                WorldMapManager.Instance.IsWorldInitialized &&
                WorldMapManager.Instance.MapGenerator != null &&
                WorldMapManager.Instance.MapGenerator.gridData != null &&
                WorldMapManager.Instance.MapGenerator.gridData.Length > 0)
            {
                OnPlayerEnteredNewStage(WorldMapManager.Instance.CurrentPlayerX, WorldMapManager.Instance.CurrentPlayerY);
            }
        }

        private void Start()
        {
            // Register to listen to the stage change event
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= OnPlayerEnteredNewStage;
                WorldMapManager.Instance.OnStageChanged += OnPlayerEnteredNewStage;
                
                // Trigger initial setup for the starting stage if not already initialized
                if (_currentStage == null &&
                    WorldMapManager.Instance.IsWorldInitialized &&
                    WorldMapManager.Instance.MapGenerator != null &&
                    WorldMapManager.Instance.MapGenerator.gridData != null)
                {
                    OnPlayerEnteredNewStage(WorldMapManager.Instance.CurrentPlayerX, WorldMapManager.Instance.CurrentPlayerY);
                }
            }
            else
            {
                Debug.LogWarning("GameManager: WorldMapManager.Instance is null at startup!");
            }

            // Register to listen to the Day/Night manager to reset cleared rooms at new day phase
            if (DayNightManager.Instance != null)
            {
                DayNightManager.Instance.OnTimePhaseChanged -= OnTimePhaseChanged;
                DayNightManager.Instance.OnTimePhaseChanged += OnTimePhaseChanged;
            }
        }

        /// <summary>
        /// Guarantees the active stage's environment and NPCs (including the starting stage Shop NPC)
        /// are spawned after WorldMapManager initializes or syncs from Host in Co-op.
        /// </summary>
        public void EnsureCurrentStageInitialized()
        {
            if (WorldMapManager.Instance == null ||
                !WorldMapManager.Instance.IsWorldInitialized ||
                WorldMapManager.Instance.MapGenerator == null ||
                WorldMapManager.Instance.MapGenerator.gridData == null)
            {
                return;
            }

            WorldMapManager.Instance.OnStageChanged -= OnPlayerEnteredNewStage;
            WorldMapManager.Instance.OnStageChanged += OnPlayerEnteredNewStage;

            int curX = WorldMapManager.Instance.CurrentPlayerX;
            int curY = WorldMapManager.Instance.CurrentPlayerY;
            bool missingEnvironment = EnvironmentManager.Instance != null && EnvironmentManager.Instance.CurrentEnvContainer == null;
            if (_currentStage == null || _currentStage.x != curX || _currentStage.y != curY || missingEnvironment)
            {
                OnPlayerEnteredNewStage(curX, curY);
                return;
            }

            // Safety net: if we are on the starting stage and no NPC is currently alive (e.g. startup race), spawn the starting Shop NPC.
            int startX = WorldMapManager.Instance.MapGenerator.spawnX;
            int startY = WorldMapManager.Instance.MapGenerator.spawnY;
            if (curX == startX && curY == startY && _activeNPCs.Count == 0 && _activeNPC == null &&
                Object.FindObjectsByType<NPCController>(FindObjectsSortMode.None).Length == 0)
            {
                SpawnNPCInstance(NPCType.Shop, new Vector3(0f, 2.0f, 3f));
            }
        }

        private void OnDestroy()
        {
            // Unregister to prevent memory leaks
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.OnStageChanged -= OnPlayerEnteredNewStage;
            }
            if (DayNightManager.Instance != null)
            {
                DayNightManager.Instance.OnTimePhaseChanged -= OnTimePhaseChanged;
            }
        }

        private void Update()
        {
            CheckStageClearedStatus();
        }

        // Called automatically whenever the player transitions coordinates
        private void OnPlayerEnteredNewStage(int x, int y)
        {
            if (WorldMapManager.Instance == null || WorldMapManager.Instance.MapGenerator == null) return;

            StageData stage = WorldMapManager.Instance.MapGenerator.GetStage(x, y);
            if (stage == null) return;

            Debug.Log($"[GameManager] Player entered stage ({x}, {y}) | Biome: {stage.biome} | Seed: {stage.stageSeed}");

            // Execute local stage gameplay spawns and audio setups
            SpawnLocalStageContent(stage);
            TheLastEmpire.Network.NetworkEnemyBridge.Instance?.NotifyClientSoloStageSpawned();
            PlayBiomeBackgroundMusic(stage.biome);
        }

        private void SpawnLocalStageContent(StageData stage)
        {
            // Exit any active building interior cleanly before swapping stages
            BuildingInteriorManager.Instance?.ExitCurrentBuilding(immediate: true);

            // Clear all floor blood puddles and mid-air blood splashes from the previous map/room
            StylizedBloodVfx.ClearAllActive();

            // Stop any running stage event (Maya runner, chaser/ambush spawn coroutines) from the previous room
            // BEFORE saving/clearing, so nothing leaks into the new room (including shop rooms).
            RandomStageEventManager.Instance?.CleanupActiveEvent();

            _lastInitializedSceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;

            // Clear all active NPCs from the previous stage (and any orphaned scene NPCs)
            ClearActiveNPCsInScene(destroyLiveObjects: true);

            // 1. Save the remaining alive enemies and items from the PREVIOUS stage before clearing
            if (_currentStage != null)
            {
                // Save remaining dropped items on the ground
                _currentStage.droppedItems.Clear();
                CollectibleItem[] itemsInScene = Object.FindObjectsByType<CollectibleItem>(FindObjectsSortMode.None);
                foreach (CollectibleItem item in itemsInScene)
                {
                    if (item != null && item.gameObject.activeInHierarchy)
                    {
                        DroppedItemData itemData = new DroppedItemData
                        {
                            itemName = item.ItemName,
                            quantity = item.Quantity,
                            isMoney = item.IsMoney,
                            moneyAmount = item.MoneyAmount,
                            posX = item.transform.position.x,
                            posY = item.transform.position.z
                        };
                        _currentStage.droppedItems.Add(itemData);
                    }
                }
                Debug.Log($"[GameManager] Saved {_currentStage.droppedItems.Count} dropped items on the ground for previous Stage ({_currentStage.x}, {_currentStage.y})");

                if (_currentStage.isCleared)
                {
                    _currentStage.remainingEnemyPrefabNames = new List<string>();
                }
                else
                {
                    _currentStage.remainingEnemyPrefabNames = new List<string>();
                    foreach (GameObject enemy in _activeEnemies)
                    {
                        if (enemy != null)
                        {
                            // Roaming Alien World Boss persists in RoamingAlienBossManager (never duplicate into stage list)
                            if (RoamingAlienBossManager.IsBossObject(enemy)) continue;

                            Health enemyHealth = enemy.GetComponent<Health>();
                            // If the enemy is alive and active in the scene, preserve it!
                            if (enemyHealth != null && !enemyHealth.IsDead && enemy.activeSelf)
                            {
                                string cleanName = enemy.name.Replace("(Clone)", "").Trim();
                                _currentStage.remainingEnemyPrefabNames.Add(cleanName);
                            }
                        }
                    }
                    Debug.Log($"[GameManager] Saved {_currentStage.remainingEnemyPrefabNames.Count} remaining enemies for previous Stage ({_currentStage.x}, {_currentStage.y})");
                }

                // ซิงค์สถานะมอนสเตอร์ที่เหลือของ Node เก่าให้เครื่องอื่นทราบก่อนออกจาก Node
                TheLastEmpire.Network.NetworkEnemyBridge.Instance?.SendStageProgressSnapshot(_currentStage);
            }

            // 2. Clear any active enemies from the previous stage dynamically
            TheLastEmpire.Network.NetworkEnemyBridge.Instance?.ClearClientPuppets(false);
            foreach (GameObject enemy in _activeEnemies)
            {
                if (enemy == null) continue;

                if (RoamingAlienBossManager.IsBossObject(enemy))
                {
                    RoamingAlienBossManager.Instance?.NotifyBossDespawnedOnStageLeave();
                    Destroy(enemy);
                    continue;
                }

                BaseEnemyAI ai = enemy.GetComponent<BaseEnemyAI>();
                string activePoolKey = ai != null ? ai.PoolKey : "";
                if (ai != null)
                {
                    ai.IsNetworkPuppet = false;
                    ai.NetworkEnemyId = -1;
                }

                if (!string.IsNullOrEmpty(activePoolKey) && ObjectPoolManager.Instance != null)
                {
                    // Reset its health before returning it to the pool
                    Health enemyHealth = enemy.GetComponent<Health>();
                    if (enemyHealth != null)
                    {
                        enemyHealth.ResetHealth();
                    }

                    ObjectPoolManager.Instance.ReturnToPool(activePoolKey, enemy);
                }
                else
                {
                    Destroy(enemy);
                }
            }
            _activeEnemies.Clear();
            _usedSectorIndices.Clear();

            // Clear any active collectible items from the previous stage dynamically
            CollectibleItem[] oldItems = Object.FindObjectsByType<CollectibleItem>(FindObjectsSortMode.None);
            foreach (CollectibleItem item in oldItems)
            {
                if (item != null)
                {
                    Destroy(item.gameObject);
                }
            }

            // Set current stage pointer
            _currentStage = stage;

            // Generate stage-specific environment obstacles and props dynamically
            if (EnvironmentManager.Instance != null)
            {
                EnvironmentManager.Instance.GenerateStageEnvironment(stage);
            }

            StageTemplateData preResolvedTemplate = null;
            bool hasPreResolvedTemplate = StageTemplateManager.Instance != null &&
                                          StageTemplateManager.Instance.TryGetTemplateForStage(stage, out preResolvedTemplate);

            // In Co-op Client mode, enemies and stage events are spawned deterministically from Host packets
            if (IsNetworkClientOnly())
            {
                // NPCs do not have a network puppet bridge. Spawn the same deterministic stage NPCs locally
                // so clients can see and interact with the NPCs that the host has in this area.
                SpawnClientStageNPCs(stage, hasPreResolvedTemplate ? preResolvedTemplate : null);
                return;
            }

            // Spawn saved dropped items back into the scene
            if (stage.droppedItems != null && stage.droppedItems.Count > 0)
            {
                Debug.Log($"[GameManager] Respawning {stage.droppedItems.Count} dropped items for Stage ({stage.x}, {stage.y})");
                foreach (DroppedItemData itemData in stage.droppedItems)
                {
                    CollectibleItem prefabToUse = itemData.isMoney ? moneyDropPrefab : itemDropPrefab;
                    if (prefabToUse != null)
                    {
                        Vector3 pos = new Vector3(itemData.posX, CollectibleItem.GROUND_Y, itemData.posY);
                        CollectibleItem spawnedItem = Instantiate(prefabToUse, pos, Quaternion.identity);
                        if (spawnedItem != null)
                        {
                            spawnedItem.SnapToGround();
                            if (itemData.isMoney)
                            {
                                spawnedItem.SetMoneyDetails(itemData.moneyAmount);
                            }
                            else
                            {
                                spawnedItem.SetItemDetails(itemData.itemName, itemData.quantity);
                            }
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[GameManager] Cannot respawn dropped item {itemData.itemName} because appropriate prefab is not assigned.");
                    }
                }
                // Clear the list after spawning to avoid duplicating if we exit again
                stage.droppedItems.Clear();
            }

            // 3. SpecialEvent handling: Survivor Camp Event templates spawn curated NPCs & loot safely;
            // generic isShopStage events fallback to default merchant if no EmptyCamp/NPC template overrides them.
            if (stage.biome == BiomeType.SpecialEvent)
            {
                bool isEmptyCamp = hasPreResolvedTemplate &&
                                   preResolvedTemplate.templateId.IndexOf("EmptyCamp", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isInhabitedCamp = hasPreResolvedTemplate && !isEmptyCamp &&
                                       ((preResolvedTemplate.npcSpawns != null && preResolvedTemplate.npcSpawns.Count > 0) ||
                                        (!string.IsNullOrEmpty(preResolvedTemplate.districtId) &&
                                         preResolvedTemplate.districtId.IndexOf("SurvivorCamp", System.StringComparison.OrdinalIgnoreCase) >= 0));
                if (isInhabitedCamp)
                {
                    SpawnStageTemplateEnemiesAndLoot(preResolvedTemplate, stage);
                    stage.isCleared = true; // Inhabited Survivor Camps are safe havens across all 9 tiles
                    return;
                }

                if (stage.isShopStage && !isEmptyCamp)
                {
                    if (hasPreResolvedTemplate)
                    {
                        SpawnStageTemplateEnemiesAndLoot(preResolvedTemplate, stage);
                    }
                    SpawnNPCInstance(NPCType.Shop, new Vector3(0f, 2.0f, 0f));
                    return;
                }
            }

            // For instant testing/debugging: Spawn the Shop NPC in the starting room
            if (WorldMapManager.Instance != null && WorldMapManager.Instance.MapGenerator != null)
            {
                int startX = WorldMapManager.Instance.MapGenerator.spawnX;
                int startY = WorldMapManager.Instance.MapGenerator.spawnY;
                if (stage.x == startX && stage.y == startY)
                {
                    SpawnNPCInstance(NPCType.Shop, new Vector3(0f, 2.0f, 3f));
                }
            }

            if (stage.isCleared)
            {
                Debug.Log($"[GameManager] Stage ({stage.x}, {stage.y}) is already cleared today. Skipping standard spawn.");
                RandomStageEventManager.Instance?.OnStageEntered(stage);
                return;
            }

            // 3b. Co-op Per-Node Progress Adoption: หากเพื่อนกำลังตีมอนค้างอยู่ใน Node นี้แล้วเราวาร์ปตามเข้ามา
            // ให้เสกเฉพาะมอนสเตอร์ที่เหลืออยู่จริงพร้อมตำแหน่งและเลือดเดิมเป๊ะ (ห้าม Respawn เต็ม 5 ตัวใหม่!)
            if (TheLastEmpire.Network.NetworkEnemyBridge.Instance != null &&
                TheLastEmpire.Network.NetworkEnemyBridge.Instance.TrySpawnFromSyncedProgress(stage))
            {
                RandomStageEventManager.Instance?.OnStageEntered(stage);
                return;
            }

            // 4. GDD: Check if stage has previously saved remaining enemies
            if (stage.remainingEnemyPrefabNames != null)
            {
                Random.InitState(stage.stageSeed + 777);
                _usedSectorIndices.Clear();
                Debug.Log($"[GameManager] Respawning {stage.remainingEnemyPrefabNames.Count} remaining saved enemies for Stage ({stage.x}, {stage.y})");
                foreach (string prefabName in stage.remainingEnemyPrefabNames)
                {
                    GameObject prefab = GetPrefabByName(prefabName);
                    if (prefab != null)
                    {
                        string pKey = GetPoolKeyForPrefab(prefab);
                        SpawnEnemyInstance(prefab, pKey);
                    }
                }
                RandomStageEventManager.Instance?.OnStageEntered(stage);
                return; // Skip new random spawning since we restored previous state!
            }

            // 4b. Handcrafted JSON Stage Template Enemies, NPCs & Loot Override
            if (StageTemplateManager.Instance != null && StageTemplateManager.Instance.TryGetTemplateForStage(stage, out StageTemplateData template))
            {
                SpawnStageTemplateEnemiesAndLoot(template, stage);
                // If this template specifies fixed enemies, use them directly; otherwise keep dynamic Day/Night enemy spawning!
                if (template.enemySpawns != null && template.enemySpawns.Count > 0)
                {
                    RandomStageEventManager.Instance?.OnStageEntered(stage);
                    return;
                }
            }

            // 5. Reset Unity's random state using the deterministic stageSeed
            // This guarantees the exact same items/enemies spawn if player returns to this stage coordinates
            Random.InitState(stage.stageSeed);

            // 6. Map stage BiomeType to BiomeGroup Flags
            BiomeGroup stageGroup = stage.biome switch
            {
                BiomeType.UrbanRuins => BiomeGroup.UrbanRuins,
                BiomeType.Highways => BiomeGroup.Highways,
                BiomeType.OvergrownForests => BiomeGroup.OvergrownForests,
                BiomeType.Highlands => BiomeGroup.Highlands,
                BiomeType.Waterways => BiomeGroup.Waterways,
                BiomeType.SuburbanVillages => BiomeGroup.SuburbanVillages,
                BiomeType.SpecialEvent => BiomeGroup.SpecialEvent,
                _ => BiomeGroup.None
            };

            // 7. Find all matching configurations (including 'All' flag or direct match)
            List<BiomeSpawnConfig> configsToSpawn = new List<BiomeSpawnConfig>();

            if (spawnConfigs != null)
            {
                foreach (BiomeSpawnConfig config in spawnConfigs)
                {
                    if (config.enemyPrefab != null && (config.biomes & stageGroup) != 0)
                    {
                        configsToSpawn.Add(config);
                    }
                }
            }

            // Fall back to default spawner if no matching configurations exist
            if (configsToSpawn.Count == 0 && defaultEnemyPrefab != null)
            {
                BiomeSpawnConfig fallbackConfig = new BiomeSpawnConfig
                {
                    biomes = stageGroup,
                    enemyPrefab = defaultEnemyPrefab,
                    poolKey = defaultPoolKey
                };
                configsToSpawn.Add(fallbackConfig);
            }

            // 8. Day/Night phase
            bool isNight = DayNightManager.Instance != null && DayNightManager.Instance.IsNight;

            // Initialize remaining enemies list to start tracking
            stage.remainingEnemyPrefabNames = new List<string>();
            _usedSectorIndices.Clear();

            // 9. Separate configs into standard enemies (Zombies) and Aliens
            List<BiomeSpawnConfig> standardConfigs = new List<BiomeSpawnConfig>();
            List<BiomeSpawnConfig> alienConfigs = new List<BiomeSpawnConfig>();

            foreach (var cfg in configsToSpawn)
            {
                if (cfg.enemyPrefab == null) continue;
                bool isAlien = cfg.enemyPrefab.GetComponent<AlienAI>() != null || 
                               cfg.enemyPrefab.name.IndexOf("Alien", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isAlien)
                {
                    alienConfigs.Add(cfg);
                }
                else
                {
                    standardConfigs.Add(cfg);
                }
            }

            // 9a. Spawn standard enemies (Zombies): กลางวันเกิด 80%, กลางคืนเกิด 20%
            foreach (BiomeSpawnConfig currentConfig in standardConfigs)
            {
                bool isTank = currentConfig.poolKey == "ZombieTank" || currentConfig.enemyPrefab.name.IndexOf("ZombieTank", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isSpitter = currentConfig.poolKey == "ZombieSpitter" || currentConfig.enemyPrefab.name.IndexOf("ZombieSpitter", System.StringComparison.OrdinalIgnoreCase) >= 0;

                float spawnProbability = isTank
                    ? (isNight ? 0.15f : 0.45f)
                    : (isSpitter ? (isNight ? 0.20f : 0.65f) : (isNight ? 0.20f : 0.80f));
                if (Random.value > spawnProbability)
                {
                    continue;
                }

                int spawnCount = (isTank || isSpitter) ? Random.Range(1, 3) : Random.Range(0, 4); // Tank/Spitter: 1-2, Others: 0-3

                // If this is a Boss, limit spawn to exactly 1
                LootDropper loot = currentConfig.enemyPrefab.GetComponent<LootDropper>();
                if (loot != null && loot.IsBoss)
                {
                    spawnCount = 1;
                }

                Debug.Log($"[GameManager] Spawning {spawnCount} enemies of type '{currentConfig.enemyPrefab.name}' on {stage.biome} stage using seed {stage.stageSeed}. (Is Night: {isNight})");

                for (int i = 0; i < spawnCount; i++)
                {
                    SpawnEnemyInstance(currentConfig.enemyPrefab, currentConfig.poolKey);
                    stage.remainingEnemyPrefabNames.Add(currentConfig.enemyPrefab.name);
                }
            }

            // 9b. Spawn Alien enemies:
            // - กลางคืน: เอเลี่ยนเป็นศัตรูหลัก โอกาสเกิด 80% ต่อชนิด สุ่ม 0-3 ตัว
            // - กลางวัน: ปิดการเกิดทั้งหมด 100% ไม่ให้เกิดเด็ดขาด
            if (alienConfigs.Count > 0 && isNight)
            {
                foreach (BiomeSpawnConfig alienCfg in alienConfigs)
                {
                    if (Random.value > 0.80f) continue;

                    int spawnCount = Random.Range(0, 4);
                    LootDropper loot = alienCfg.enemyPrefab.GetComponent<LootDropper>();
                    if (loot != null && loot.IsBoss) spawnCount = 1;

                    Debug.Log($"[GameManager] Spawning {spawnCount} alien(s) '{alienCfg.enemyPrefab.name}' at Night.");
                    for (int i = 0; i < spawnCount; i++)
                    {
                        SpawnEnemyInstance(alienCfg.enemyPrefab, alienCfg.poolKey);
                        stage.remainingEnemyPrefabNames.Add(alienCfg.enemyPrefab.name);
                    }
                }
            }

            // 9.5 Robot Patrol Ambush (สุ่มเกิดหุ่นยนต์ตอนเปลี่ยนด่าน)
            TrySpawnRobotPatrol(stage);

            // 10. Evaluate & Trigger Dynamic Random Encounters / Events
            if (RandomStageEventManager.Instance != null)
            {
                RandomStageEventManager.Instance.OnStageEntered(stage);
            }
        }

        /// <summary>
        /// สุ่มเกิดหุ่นยนต์ (Robot) ตอนเปลี่ยนด่าน:
        /// - ก่อนฆ่ามอนครบ 50 ตัว: โอกาสเกิด 10% (กลางวันหรือกลางคืน) สุ่มเกิด 1 - 2 ตัว
        /// - หลังฆ่ามอนครบ 50 ตัว: โอกาสเกิด 25% (กลางวัน 25%, กลางคืน 25%) สุ่มเกิด 2 - 4 ตัว
        /// </summary>
        private void TrySpawnRobotPatrol(StageData stage)
        {
            if (stage == null) return;

            bool isNight = DayNightManager.Instance != null && DayNightManager.Instance.IsNight;
            bool reachedKillThreshold = _totalEnemiesDefeated >= 50;

            float spawnProbability = reachedKillThreshold ? 0.25f : 0.10f;
            if (Random.value > spawnProbability)
            {
                return;
            }

            int spawnCount = reachedKillThreshold ? Random.Range(2, 5) : Random.Range(1, 3); // 2-4 ตัว หรือ 1-2 ตัว

            // รายชื่อ PoolKey ของหุ่นยนต์ลาดตระเวน (ไม่รวมบอส)
            string[] robotPoolKeys = new string[]
            {
                "RobotNormal",
                "RobotBlade",
                "RobotDrone",
                "RobotGunner",
                "RobotKamikaze",
                "RobotLaser",
                "RobotTanker"
            };

            Debug.Log($"[GameManager] Robot Patrol Incursion! Spawning {spawnCount} robots (Total Kills: {_totalEnemiesDefeated}, Chance: {spawnProbability * 100}%, IsNight: {isNight})");

            for (int i = 0; i < spawnCount; i++)
            {
                string chosenKey = robotPoolKeys[Random.Range(0, robotPoolKeys.Length)];
                GameObject prefab = GetPrefabByName(chosenKey);

                if (prefab != null)
                {
                    SpawnEnemyInstance(prefab, chosenKey);
                    stage.remainingEnemyPrefabNames.Add(prefab.name);
                }
            }
        }

        private struct SpawnSector
        {
            public string name;
            public float minX;
            public float maxX;
            public float minZ;
            public float maxZ;
            public Vector3 center;

            public SpawnSector(string name, float minX, float maxX, float minZ, float maxZ)
            {
                this.name = name;
                this.minX = minX;
                this.maxX = maxX;
                this.minZ = minZ;
                this.maxZ = maxZ;
                this.center = new Vector3((minX + maxX) * 0.5f, 0.2f, (minZ + maxZ) * 0.5f);
            }
        }

        // 12 distinct spatial sectors across the 32x18m stage ensuring enemies spawn widely dispersed across corners & edges
        private static readonly SpawnSector[] StageSectors = new SpawnSector[]
        {
            // Row 0: North / Top side (Z: 3.2 to 6.2)
            new SpawnSector("Top-Left (NW)",       -12.0f, -6.5f,   3.2f,  6.2f),
            new SpawnSector("Top-Mid-Left",         -6.0f, -1.0f,   3.2f,  6.2f),
            new SpawnSector("Top-Mid-Right",         1.0f,  6.0f,   3.2f,  6.2f),
            new SpawnSector("Top-Right (NE)",        6.5f, 12.0f,   3.2f,  6.2f),

            // Row 1: Middle band (Z: -1.8 to 1.8)
            new SpawnSector("Far-West",            -12.0f, -7.0f,  -1.8f,  1.8f),
            new SpawnSector("Inner-West",           -6.0f, -1.5f,  -1.8f,  1.8f),
            new SpawnSector("Inner-East",            1.5f,  6.0f,  -1.8f,  1.8f),
            new SpawnSector("Far-East",              7.0f, 12.0f,  -1.8f,  1.8f),

            // Row 2: South / Bottom side (Z: -6.2 to -3.2)
            new SpawnSector("Bottom-Left (SW)",    -12.0f, -6.5f,  -6.2f, -3.2f),
            new SpawnSector("Bottom-Mid-Left",      -6.0f, -1.0f,  -6.2f, -3.2f),
            new SpawnSector("Bottom-Mid-Right",      1.0f,  6.0f,  -6.2f, -3.2f),
            new SpawnSector("Bottom-Right (SE)",     6.5f, 12.0f,  -6.2f, -3.2f),
        };

        private void SpawnEnemyInstance(GameObject prefab, string pKey)
        {
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;

            Vector3 spawnPos = FindDistributedSpawnPosition(playerPos);
            SpawnEnemyInstanceAt(prefab, pKey, spawnPos, Quaternion.identity);
        }

        public Vector3 FindClearBossSpawnPosition(Vector3 playerPos)
        {
            return FindDistributedSpawnPosition(playerPos);
        }

        public GameObject SpawnEnemyInstanceAt(GameObject prefab, string pKey, Vector3 spawnPos, Quaternion spawnRot)
        {
            if (prefab == null) return null;

            // Remove null or inactive enemies from tracking list
            _activeEnemies.RemoveAll(e => e == null || !e.activeInHierarchy);

            // Sync physics transforms so newly instantiated obstacles have up-to-date colliders
            Physics.SyncTransforms();

            GameObject enemy;
            if (!string.IsNullOrEmpty(pKey) && ObjectPoolManager.Instance != null)
            {
                enemy = ObjectPoolManager.Instance.SpawnFromPool(pKey, spawnPos, spawnRot);
            }
            else
            {
                enemy = Instantiate(prefab, spawnPos, spawnRot);
            }

            if (enemy != null)
            {
                enemy.transform.SetPositionAndRotation(spawnPos, spawnRot);
                Rigidbody enemyRb = enemy.GetComponent<Rigidbody>();
                if (enemyRb != null)
                {
                    enemyRb.position = spawnPos;
                    enemyRb.linearVelocity = Vector3.zero;
                }
                _activeEnemies.Add(enemy);
            }
            return enemy;
        }

        private void SpawnStageTemplateEnemiesAndLoot(StageTemplateData template, StageData stage)
        {
            if (template == null || stage == null) return;

            Debug.Log($"[GameManager] Spawning enemies, loot, and NPCs from template '{template.templateName}' (ID: {template.templateId}) for Stage ({stage.x}, {stage.y})");

            stage.remainingEnemyPrefabNames = new List<string>();
            _usedSectorIndices.Clear();

            // 1. Spawn NPCs
            SpawnStageTemplateNPCs(template);

            // 2. Spawn Loot
            if (template.lootSpawns != null)
            {
                foreach (var loot in template.lootSpawns)
                {
                    CollectibleItem prefabToUse = loot.isMoney ? moneyDropPrefab : itemDropPrefab;
                    if (prefabToUse != null)
                    {
                        Vector3 pos = new Vector3(loot.position.x, CollectibleItem.GROUND_Y, loot.position.z);
                        CollectibleItem spawned = Instantiate(prefabToUse, pos, Quaternion.identity);
                        if (spawned != null)
                        {
                            spawned.SnapToGround();
                            if (loot.isMoney) spawned.SetMoneyDetails(loot.moneyAmount);
                            else spawned.SetItemDetails(loot.itemName, loot.quantity);
                        }
                    }
                }
            }

            // 3. Spawn Enemies
            if (template.enemySpawns != null)
            {
                foreach (var spawn in template.enemySpawns)
                {
                    GameObject prefab = GetPrefabByName(spawn.enemyPrefabName);
                    if (prefab == null)
                    {
                        prefab = AddressableManager.LoadAsset<GameObject>($"Prefabs/Character/{spawn.enemyPrefabName}");
                    }
                    if (prefab != null)
                    {
                        string pKey = GetPoolKeyForPrefab(prefab);
                        GameObject enemyObj = SpawnEnemyInstanceAt(prefab, pKey, spawn.position, Quaternion.Euler(spawn.rotation));
                        if (enemyObj != null)
                        {
                            stage.remainingEnemyPrefabNames.Add(prefab.name);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[GameManager] Template enemy prefab not found: {spawn.enemyPrefabName}");
                    }
                }
            }
        }

        private Vector3 FindDistributedSpawnPosition(Vector3 playerPos)
        {
            // 1. Gather all sectors that haven't been claimed yet in this stage
            List<int> availableSectorIndices = new List<int>();
            for (int i = 0; i < StageSectors.Length; i++)
            {
                if (!_usedSectorIndices.Contains(i))
                {
                    availableSectorIndices.Add(i);
                }
            }

            // If all sectors were used (e.g. >12 enemies), reset so all sectors are available again
            if (availableSectorIndices.Count == 0)
            {
                _usedSectorIndices.Clear();
                for (int i = 0; i < StageSectors.Length; i++)
                {
                    availableSectorIndices.Add(i);
                }
            }

            // 2. Prioritize sectors that maintain generous distance from player (>= 4.5m) and existing enemies (>= 4.5m)
            List<int> preferredSectors = new List<int>();
            List<int> acceptableSectors = new List<int>();

            foreach (int idx in availableSectorIndices)
            {
                SpawnSector sector = StageSectors[idx];
                float distToPlayer = Vector3.Distance(sector.center, playerPos);

                float minDistToEnemy = float.MaxValue;
                foreach (GameObject enemy in _activeEnemies)
                {
                    if (enemy != null && enemy.activeInHierarchy)
                    {
                        float d = Vector3.Distance(sector.center, enemy.transform.position);
                        if (d < minDistToEnemy) minDistToEnemy = d;
                    }
                }

                if (distToPlayer >= 4.5f && minDistToEnemy >= 4.5f)
                {
                    preferredSectors.Add(idx);
                }
                else if (distToPlayer >= 3.2f && minDistToEnemy >= 3.2f)
                {
                    acceptableSectors.Add(idx);
                }
            }

            List<int> candidateSectors = preferredSectors.Count > 0 ? preferredSectors :
                                        (acceptableSectors.Count > 0 ? acceptableSectors : availableSectorIndices);

            // Shuffle candidates so enemy choice is randomized across available zones
            ShuffleList(candidateSectors);

            // 3. Try finding an obstacle-free point inside each candidate sector
            foreach (int sectorIdx in candidateSectors)
            {
                SpawnSector sector = StageSectors[sectorIdx];

                for (int attempt = 0; attempt < 8; attempt++)
                {
                    float x = Random.Range(sector.minX + 0.3f, sector.maxX - 0.3f);
                    float z = Random.Range(sector.minZ + 0.3f, sector.maxZ - 0.3f);
                    Vector3 candidatePos = new Vector3(x, 0.2f, z);

                    if (Vector3.Distance(candidatePos, playerPos) < 3.8f) continue;

                    bool tooCloseToEnemy = false;
                    foreach (GameObject enemy in _activeEnemies)
                    {
                        if (enemy != null && enemy.activeInHierarchy && Vector3.Distance(candidatePos, enemy.transform.position) < 4.2f)
                        {
                            tooCloseToEnemy = true;
                            break;
                        }
                    }
                    if (tooCloseToEnemy) continue;

                    if (IsPositionSafeFromObstacles(candidatePos))
                    {
                        _usedSectorIndices.Add(sectorIdx);
                        return candidatePos;
                    }
                }
            }

            // 4. Fallback: Find the globally most isolated point on map maximizing distance from all existing enemies
            return FindFurthestIsolatedPoint(playerPos);
        }

        private bool IsPositionSafeFromObstacles(Vector3 candidatePos)
        {
            Collider[] colliders = Physics.OverlapSphere(candidatePos, 0.65f);
            foreach (Collider col in colliders)
            {
                if (col == null || col.isTrigger) continue;
                if (IsIgnorableGroundOrWalkable(col)) continue;

                // Hit a solid building, wall, prop, or blocker
                return false;
            }
            return true;
        }

        private bool IsIgnorableGroundOrWalkable(Collider col)
        {
            if (col == null || col.isTrigger) return true;
            if (col.CompareTag("Ground")) return true;

            string colName = col.gameObject.name.ToLowerInvariant();
            if (colName.Contains("ground") || 
                colName.Contains("floor") || 
                colName.Contains("road") || 
                colName.Contains("street") || 
                colName.Contains("terrain") ||
                colName.Contains("plane"))
            {
                return true;
            }

            // Flat floor colliders (height <= 0.25m) are safe walkable surfaces
            if (col.bounds.max.y <= 0.25f && col.bounds.size.y <= 0.5f)
            {
                return true;
            }

            return false;
        }

        private Vector3 FindFurthestIsolatedPoint(Vector3 playerPos)
        {
            float maxSpawnX = 12.0f;
            float maxSpawnZ = 6.0f;

            Vector3 bestPos = Vector3.zero;
            float bestScore = -1f;

            // Sample a 5x4 grid across the stage
            for (float x = -maxSpawnX; x <= maxSpawnX; x += 6.0f)
            {
                for (float z = -maxSpawnZ; z <= maxSpawnZ; z += 4.0f)
                {
                    Vector3 candidatePos = new Vector3(x, 0.2f, z);

                    if (Vector3.Distance(candidatePos, playerPos) < 3.2f) continue;
                    if (!IsPositionSafeFromObstacles(candidatePos)) continue;

                    float minDistToEnemy = float.MaxValue;
                    foreach (GameObject enemy in _activeEnemies)
                    {
                        if (enemy != null && enemy.activeInHierarchy)
                        {
                            float d = Vector3.Distance(candidatePos, enemy.transform.position);
                            if (d < minDistToEnemy) minDistToEnemy = d;
                        }
                    }

                    float score = minDistToEnemy == float.MaxValue ? 100f : minDistToEnemy;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPos = candidatePos;
                    }
                }
            }

            if (bestScore > 0f)
            {
                return bestPos;
            }

            // Absolute fallback: pick opposite corner from player
            float oppX = playerPos.x > 0 ? -9.5f : 9.5f;
            float oppZ = playerPos.z > 0 ? -4.5f : 4.5f;
            return new Vector3(oppX, 0.2f, oppZ);
        }

        private void ShuffleList<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                T temp = list[i];
                list[i] = list[j];
                list[j] = temp;
            }
        }

        public GameObject GetPrefabByName(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (defaultEnemyPrefab != null && defaultEnemyPrefab.name == prefabName)
            {
                return defaultEnemyPrefab;
            }
            if (spawnConfigs != null)
            {
                foreach (BiomeSpawnConfig config in spawnConfigs)
                {
                    if (config.enemyPrefab != null && config.enemyPrefab.name == prefabName)
                    {
                        return config.enemyPrefab;
                    }
                }
            }
            return AddressableManager.LoadAsset<GameObject>($"Prefabs/Character/{prefabName}");
        }

        public string GetPoolKeyForPrefab(GameObject prefab)
        {
            if (prefab == null) return null;
            if (defaultEnemyPrefab != null && defaultEnemyPrefab == prefab)
            {
                return defaultPoolKey;
            }
            if (spawnConfigs != null)
            {
                foreach (BiomeSpawnConfig config in spawnConfigs)
                {
                    if (config.enemyPrefab == prefab)
                    {
                        return config.poolKey;
                    }
                }
            }
            return prefab.name;
        }

        private void CheckStageClearedStatus()
        {
            if (WorldMapManager.Instance == null || WorldMapManager.Instance.MapGenerator == null) return;

            int x = WorldMapManager.Instance.CurrentPlayerX;
            int y = WorldMapManager.Instance.CurrentPlayerY;
            StageData stage = WorldMapManager.Instance.MapGenerator.GetStage(x, y);
            if (stage == null || stage.isCleared) return;

            // ห้องว่างที่ยังไม่มีศัตรู (เช่น ช่วง 0.4 วิ ก่อนฝูงไล่ Maya เกิด) ต้องไม่ถูกนับว่าเคลียร์
            if (_activeEnemies.Count == 0) return;

            // Check if all spawned enemies in the current room are defeated
            bool allEnemiesDead = true;
            foreach (GameObject enemy in _activeEnemies)
            {
                if (enemy != null && enemy.activeSelf)
                {
                    Health enemyHealth = enemy.GetComponent<Health>();
                    if (enemyHealth != null && !enemyHealth.IsDead)
                    {
                        allEnemiesDead = false;
                        break;
                    }
                }
            }

            if (allEnemiesDead)
            {
                stage.isCleared = true;
                if (stage.remainingEnemyPrefabNames != null)
                {
                    stage.remainingEnemyPrefabNames.Clear();
                }
                TheLastEmpire.Network.NetworkEnemyBridge.Instance?.SendStageProgressSnapshot(stage);
                Debug.Log($"[GameManager] Stage ({x}, {y}) has been successfully CLEARED! Enemies will not respawn until a new Day begins.");
            }
        }

        private void OnTimePhaseChanged(bool isNight)
        {
            // Transitioning from Night to Day (isNight is false) indicates a "new Day starts"!
            if (!isNight && WorldMapManager.Instance != null && WorldMapManager.Instance.MapGenerator != null)
            {
                Debug.Log("[GameManager] A new Day has started! Resetting all cleared stages, remaining enemy counts, and dropped items.");
                TheLastEmpire.Network.NetworkEnemyBridge.Instance?.ClearStageProgressCache();
                
                // Reset isCleared status, clear saved enemy lists, and clear persistent dropped items of all map stages to allow fresh respawning
                foreach (StageData stage in WorldMapManager.Instance.MapGenerator.gridData)
                {
                    if (stage != null)
                    {
                        stage.isCleared = false;
                        stage.remainingEnemyPrefabNames = null; // resets to trigger fresh spawning
                        stage.droppedItems.Clear(); // clear any items that were left on the ground
                    }
                }
            }
        }

        private void SpawnClientStageNPCs(StageData stage, StageTemplateData template)
        {
            if (stage == null) return;

            bool hasTemplate = template != null;
            bool isEmptyCamp = hasTemplate &&
                               !string.IsNullOrEmpty(template.templateId) &&
                               template.templateId.IndexOf("EmptyCamp", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isInhabitedCamp = hasTemplate && !isEmptyCamp &&
                                   ((template.npcSpawns != null && template.npcSpawns.Count > 0) ||
                                    (!string.IsNullOrEmpty(template.districtId) &&
                                     template.districtId.IndexOf("SurvivorCamp", System.StringComparison.OrdinalIgnoreCase) >= 0));

            if (stage.biome == BiomeType.SpecialEvent)
            {
                if (isInhabitedCamp)
                {
                    SpawnStageTemplateNPCs(template);
                    return;
                }

                if (stage.isShopStage && !isEmptyCamp)
                {
                    SpawnStageTemplateNPCs(template);
                    SpawnNPCInstance(NPCType.Shop, new Vector3(0f, 2.0f, 0f));
                    return;
                }
            }

            // Match the host's starting-stage test shop spawn.
            if (WorldMapManager.Instance != null && WorldMapManager.Instance.MapGenerator != null)
            {
                int startX = WorldMapManager.Instance.MapGenerator.spawnX;
                int startY = WorldMapManager.Instance.MapGenerator.spawnY;
                if (stage.x == startX && stage.y == startY)
                {
                    SpawnNPCInstance(NPCType.Shop, new Vector3(0f, 2.0f, 3f));
                }
            }

            if (!stage.isCleared && stage.remainingEnemyPrefabNames == null)
            {
                SpawnStageTemplateNPCs(template);
            }
        }

        private void SpawnStageTemplateNPCs(StageTemplateData template)
        {
            if (template == null || template.npcSpawns == null) return;

            foreach (StageNPCSpawnPoint npc in template.npcSpawns)
            {
                SpawnNPCInstance(npc);
            }
        }

        public void SpawnNPCInstance(StageNPCSpawnPoint spawnPoint)
        {
            if (spawnPoint == null) return;
            Quaternion rot = Quaternion.Euler(spawnPoint.rotation);
            NPCController npc = SpawnNPCInstanceInternal(
                spawnPoint.npcType,
                spawnPoint.position,
                rot,
                spawnPoint.npcId,
                allowDatabaseFallback: string.IsNullOrWhiteSpace(spawnPoint.modelPrefab),
                out bool resolvedFromDatabase);
            if (npc != null)
            {
                npc.ApplyTemplateOverride(spawnPoint, resolvedFromDatabase);
            }
        }

        public void SpawnNPCInstance(NPCType type, Vector3 spawnPos)
        {
            SpawnNPCInstance(type, spawnPos, null);
        }

        public void SpawnNPCInstance(NPCType type, Vector3 spawnPos, string npcId)
        {
            // Default standalone spawns face toward the isometric camera (-Z) until a player approaches
            SpawnNPCInstanceInternal(type, spawnPos, Quaternion.Euler(0f, 180f, 0f), npcId, allowDatabaseFallback: true, out _);
        }

        private NPCController SpawnNPCInstanceInternal(NPCType type, Vector3 spawnPos, Quaternion spawnRot, string npcId, bool allowDatabaseFallback, out bool resolvedFromDatabase)
        {
            NPCDataSO dataToUse = null;
            if (!string.IsNullOrEmpty(npcId) && NPCDatabase.Instance != null)
            {
                dataToUse = NPCDatabase.Instance.GetNPCById(npcId);
            }
            if (dataToUse == null && allowDatabaseFallback && NPCDatabase.Instance != null)
            {
                if (type == NPCType.Shop)
                {
                    dataToUse = NPCDatabase.Instance.GetDefaultMerchant();
                }
                else
                {
                    var list = NPCDatabase.Instance.GetNPCsByType(type);
                    if (list.Count > 0) dataToUse = list[0];
                }
            }
            resolvedFromDatabase = dataToUse != null;

            NPCController spawnedController;
            if (npcPrefab != null)
            {
                _activeNPC = Instantiate(npcPrefab, spawnPos, spawnRot);
                _activeNPCs.Add(_activeNPC);
                NPCController npc = _activeNPC.GetComponent<NPCController>();
                if (npc == null)
                {
                    npc = _activeNPC.AddComponent<NPCController>();
                }

                if (dataToUse != null)
                {
                    npc.ApplyData(dataToUse);
                }
                else
                {
                    npc.ClearBakedNpcData();
                    npc.SetNPCType(type);
                    if (type == NPCType.Shop)
                    {
                        npc.SetDialogueId("Merchant_Intro");
                    }
                }

                if (type == NPCType.Shop && _currentStage != null)
                {
                    if (_currentStage.savedShopItems != null && _currentStage.savedShopItems.Count > 0 && dataToUse == null)
                    {
                        npc.SetShopItems(_currentStage.savedShopItems);
                    }
                    else if (dataToUse == null)
                    {
                        _currentStage.savedShopItems = npc.ShopItems;
                    }
                }
                spawnedController = npc;
            }
            else
            {
                // Fallback: Create a clean programmatic capsule for NPC
                _activeNPC = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _activeNPCs.Add(_activeNPC);
                _activeNPC.name = $"{type}NPC_Fallback";
                _activeNPC.transform.position = spawnPos;
                _activeNPC.transform.rotation = spawnRot;
                _activeNPC.transform.localScale = new Vector3(1f, 1f, 1f);

                NPCController npc = _activeNPC.AddComponent<NPCController>();
                if (dataToUse != null)
                {
                    npc.ApplyData(dataToUse);
                }
                else
                {
                    npc.SetNPCType(type);
                    if (type == NPCType.Shop)
                    {
                        npc.SetDialogueId("Merchant_Intro");
                    }
                }

                if (type == NPCType.Shop && _currentStage != null)
                {
                    if (_currentStage.savedShopItems != null && _currentStage.savedShopItems.Count > 0 && dataToUse == null)
                    {
                        npc.SetShopItems(_currentStage.savedShopItems);
                    }
                    else if (dataToUse == null)
                    {
                        _currentStage.savedShopItems = npc.ShopItems;
                    }
                }

                Renderer rend = _activeNPC.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    rend.material.color = dataToUse != null && dataToUse.tintColor != Color.white 
                        ? dataToUse.tintColor 
                        : new Color(0f, 0.9f, 1f);
                }
                spawnedController = npc;
            }

            return spawnedController;
        }

        private void PlayBiomeBackgroundMusic(BiomeType biome)
        {
            // Placeholder: Switch audio tracks based on current biome type
            // e.g. SoundManager.Instance.PlayMusic(biomeMusicDictionary[biome]);
        }

        private void OnDrawGizmosSelected()
        {
            // Visualize 12 spawn sectors in Unity Scene view for easy debugging
            Color[] colors = new Color[]
            {
                new Color(0f, 1f, 0.5f, 0.25f),
                new Color(0f, 0.7f, 1f, 0.25f),
                new Color(1f, 0.8f, 0.2f, 0.25f),
                new Color(1f, 0.3f, 0.5f, 0.25f)
            };

            for (int i = 0; i < StageSectors.Length; i++)
            {
                var s = StageSectors[i];
                Gizmos.color = colors[i % colors.Length];
                Vector3 size = new Vector3(s.maxX - s.minX, 0.4f, s.maxZ - s.minZ);
                Gizmos.DrawCube(s.center, size);
                Gizmos.color = Color.white;
                Gizmos.DrawWireCube(s.center, size);
            }
        }
    }
}
