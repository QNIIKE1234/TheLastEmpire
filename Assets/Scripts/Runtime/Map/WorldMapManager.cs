using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    public class WorldMapManager : MonoBehaviour
    {
        public static WorldMapManager Instance { get; private set; }

        [SerializeField] private WorldMapGenerator mapGenerator;

        public int CurrentPlayerX { get; private set; }
        public int CurrentPlayerY { get; private set; }
        public bool IsWorldInitialized { get; private set; } = false;

        private bool _hasRunInitialStart = false;
        private bool _hasInitializedCurrentScene = false;

        public delegate void StageChangedHandler(int newX, int newY);
        public event StageChangedHandler OnStageChanged;

        public WorldMapGenerator MapGenerator
        {
            get { return mapGenerator; }
            set { mapGenerator = value; }
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private static bool IsGameplaySceneName(string sceneName)
        {
            return string.Equals(sceneName, "Gameplay_3D", System.StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(sceneName, "Gameplay", System.StringComparison.OrdinalIgnoreCase);
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (Instance != this) return;

            IsWorldInitialized = false;
            _hasInitializedCurrentScene = false;

            if (!IsGameplaySceneName(scene.name))
            {
                return;
            }

            // On a subsequent load of Gameplay_3D (e.g. returning to Lobby / Retry), DontDestroyOnLoad
            // means Unity will NOT invoke Start() again — schedule initialization for the new scene.
            if (_hasRunInitialStart)
            {
                StartCoroutine(InitializeWorldNextFrameForReloadedScene());
            }
        }

        private System.Collections.IEnumerator InitializeWorldNextFrameForReloadedScene()
        {
            yield return null;
            if (Instance == this && !_hasInitializedCurrentScene &&
                IsGameplaySceneName(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
            {
                InitializeWorldForCurrentGameplayScene();
            }
        }

        private void Start()
        {
            _hasRunInitialStart = true;
            if (IsGameplaySceneName(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
            {
                InitializeWorldForCurrentGameplayScene();
            }
        }

        private void InitializeWorldForCurrentGameplayScene()
        {
            if (_hasInitializedCurrentScene || mapGenerator == null) return;
            _hasInitializedCurrentScene = true;

            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineClient)
            {
                // 1. If Host already sent authoritative Gameplay_3D world state (e.g., Late Join), apply it directly.
                if (TheLastEmpire.Network.NetworkStageSyncManager.Instance != null &&
                    TheLastEmpire.Network.NetworkStageSyncManager.Instance.HasPendingHostWorld)
                {
                    TheLastEmpire.Network.NetworkStageSyncManager.Instance.TryApplyPendingHostWorldOnSceneLoad();
                }
                // 2. Otherwise use the deterministic matchWorldSeed sent by HostStartGameplay / HostRetryMatch.
                else if (TheLastEmpire.Network.EmpireNetworkManager.PendingMatchWorldSeed != 0)
                {
                    ResetMapProgression();
                    StartNewGame(TheLastEmpire.Network.EmpireNetworkManager.PendingMatchWorldSeed);
                }
                // 3. If already initialized earlier during sceneLoaded by NetworkStageSyncManager, do NOT wipe progression!
                else if (IsWorldInitialized && mapGenerator.gridData != null)
                {
                    GameManager.Instance?.EnsureCurrentStageInitialized();
                }
                else
                {
                    // Still waiting for Host's authoritative seed broadcast — allow TryApplyPendingHostWorldOnSceneLoad to initialize when it arrives.
                    _hasInitializedCurrentScene = false;
                }
            }
            else if (MainMenuManager.ShouldLoadSave && SaveSystem.HasSaveFile())
            {
                MainMenuManager.ShouldLoadSave = false;
                LoadGame();
            }
            else
            {
                // Reset persistent editor memory at startup so it doesn't auto-save exploration
                ResetMapProgression();

                // ใช้ WorldSeed เดียวกันกับที่ส่งให้ Client ตอนกดเริ่มเกม (หรือใช้ Seed ของ Tutorial 3x3 Sandbox / สุ่มใหม่ถ้าเล่นออฟไลน์)
                int seedToUse;
                if (!TheLastEmpire.Network.EmpireNetworkManager.IsOnline && TutorialManager.IsTutorialSandboxActive)
                {
                    seedToUse = TutorialManager.TutorialWorldSeed;
                }
                else
                {
                    seedToUse = (TheLastEmpire.Network.EmpireNetworkManager.IsOnline && TheLastEmpire.Network.EmpireNetworkManager.PendingMatchWorldSeed != 0)
                        ? TheLastEmpire.Network.EmpireNetworkManager.PendingMatchWorldSeed
                        : Random.Range(1000, 99999);
                }
                StartNewGame(seedToUse);
            }
        }

        public void StartNewGame(int seed)
        {
            if (mapGenerator == null)
            {
                Debug.LogError("WorldMapManager: WorldMapGenerator asset reference is missing!");
                return;
            }

            mapGenerator.seed = seed;
            mapGenerator.GenerateMap();
            if (StageTemplateManager.Instance != null)
            {
                StageTemplateManager.Instance.StampDistrictsOntoWorldMap(mapGenerator, force: true);
                if (TutorialManager.IsTutorialSandboxActive)
                {
                    StageTemplateManager.Instance.StampTutorial3x3District(mapGenerator);
                }
            }

            // Pre-roll the Roaming Alien World Boss stage (50,000 persistent HP) before first stage entry
            RoamingAlienBossManager.Instance?.InitializeForNewWorld(mapGenerator, seed);

            IsWorldInitialized = true;
            _hasInitializedCurrentScene = true;
            InitializePlayerCoordinates();

            if (TheLastEmpire.Network.EmpireNetworkManager.IsOnlineHost)
            {
                TheLastEmpire.Network.NetworkStageSyncManager.Instance?.CaptureHostStageState();
                TheLastEmpire.Network.EmpireNetworkManager.Instance?.BroadcastHostWorldStateToAllClients();
            }
        }

        public void RefreshCurrentStage()
        {
            if (!IsWorldInitialized || mapGenerator == null) return;
            OnStageChanged?.Invoke(CurrentPlayerX, CurrentPlayerY);
        }

        private void InitializePlayerCoordinates()
        {
            if (mapGenerator == null) return;

            CurrentPlayerX = mapGenerator.spawnX;
            CurrentPlayerY = mapGenerator.spawnY;

            // Reveal and clear the starting location (Safe Zone)
            StageData startingStage = mapGenerator.GetStage(CurrentPlayerX, CurrentPlayerY);
            if (startingStage != null)
            {
                startingStage.isExplored = true;
                startingStage.isCleared = true; // Make starting stage a safe zone by default!
            }

            // Trigger the initial stage update event so that visualizers and managers set up correctly
            OnStageChanged?.Invoke(CurrentPlayerX, CurrentPlayerY);
        }

        public void SaveGame()
        {
            if (mapGenerator == null || mapGenerator.gridData == null)
            {
                Debug.LogError("WorldMapManager: Cannot save game. Map data is not generated.");
                return;
            }

            SaveData data = new SaveData
            {
                worldSeed = mapGenerator.seed,
                playerCoordX = CurrentPlayerX,
                playerCoordY = CurrentPlayerY
            };

            if (RoamingAlienBossManager.Instance != null)
            {
                data.alienBossStageX = RoamingAlienBossManager.Instance.BossStageX;
                data.alienBossStageY = RoamingAlienBossManager.Instance.BossStageY;
                data.alienBossRemainingHp = RoamingAlienBossManager.Instance.RemainingHealth;
                data.alienBossDefeated = RoamingAlienBossManager.Instance.IsDefeated;
            }

            for (int i = 0; i < mapGenerator.gridData.Length; i++)
            {
                StageData stage = mapGenerator.gridData[i];
                if (stage.isExplored)
                {
                    data.exploredStageIndices.Add(i);
                }
                if (stage.isCleared)
                {
                    data.clearedStageIndices.Add(i);
                }
            }

            SaveSystem.Save(data);
        }

        public bool LoadGame()
        {
            if (!SaveSystem.HasSaveFile())
            {
                Debug.LogWarning("WorldMapManager: No save file exists to load.");
                return false;
            }

            SaveData data = SaveSystem.Load();
            if (data == null) return false;

            if (mapGenerator == null)
            {
                Debug.LogError("WorldMapManager: WorldMapGenerator asset reference is missing!");
                return false;
            }

            mapGenerator.seed = data.worldSeed;
            mapGenerator.GenerateMap();
            if (StageTemplateManager.Instance != null)
            {
                StageTemplateManager.Instance.StampDistrictsOntoWorldMap(mapGenerator, force: true);
            }

            CurrentPlayerX = data.playerCoordX;
            CurrentPlayerY = data.playerCoordY;

            // Restore explored / cleared status from save data
            foreach (int index in data.exploredStageIndices)
            {
                if (index >= 0 && index < mapGenerator.gridData.Length)
                {
                    mapGenerator.gridData[index].isExplored = true;
                }
            }

            foreach (int index in data.clearedStageIndices)
            {
                if (index >= 0 && index < mapGenerator.gridData.Length)
                {
                    mapGenerator.gridData[index].isCleared = true;
                }
            }

            RoamingAlienBossManager.Instance?.RestoreFromSave(
                mapGenerator,
                data.alienBossStageX,
                data.alienBossStageY,
                data.alienBossRemainingHp,
                data.alienBossDefeated);

            IsWorldInitialized = true;
            _hasInitializedCurrentScene = true;
            Debug.Log("WorldMapManager: Game state successfully loaded and restored.");
            OnStageChanged?.Invoke(CurrentPlayerX, CurrentPlayerY);
            return true;
        }

        public void MovePlayer(int targetX, int targetY)
        {
            if (mapGenerator == null) return;

            if (targetX >= 0 && targetX < WorldMapGenerator.GridSize &&
                targetY >= 0 && targetY < WorldMapGenerator.GridSize)
            {
                CurrentPlayerX = targetX;
                CurrentPlayerY = targetY;

                // Reveal the newly visited stage (Fog of War)
                StageData newStage = mapGenerator.GetStage(CurrentPlayerX, CurrentPlayerY);
                if (newStage != null)
                {
                    newStage.isExplored = true;
                }

                OnStageChanged?.Invoke(CurrentPlayerX, CurrentPlayerY);
            }
        }

        [ContextMenu("Reset Map Exploration")]
        public void ResetMapProgression()
        {
            if (mapGenerator == null || mapGenerator.gridData == null) return;
            foreach (var stage in mapGenerator.gridData)
            {
                if (stage != null)
                {
                    stage.isExplored = false;
                    stage.isCleared = false;
                    stage.remainingEnemyPrefabNames = null;
                    stage.droppedItems?.Clear();
                }
            }
        }
    }
}
