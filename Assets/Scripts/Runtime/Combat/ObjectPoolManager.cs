using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    public class ObjectPoolManager : MonoBehaviour
    {
        public static ObjectPoolManager Instance { get; private set; }

        [System.Serializable]
        public struct Pool
        {
            public string key;
            public GameObject prefab;
            public int size;
        }

        [Header("Pool Configurations")]
        [SerializeField] private List<Pool> pools;

        private Dictionary<string, Queue<GameObject>> _poolDictionary;
        private Dictionary<string, GameObject> _prefabDictionary;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                InitializePools();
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

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            CleanAndRebuildPools();
        }

        private void CleanAndRebuildPools()
        {
            // Destroy all currently pooled child objects
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            if (_poolDictionary != null) _poolDictionary.Clear();
            if (_prefabDictionary != null) _prefabDictionary.Clear();

            InitializePools();
            Debug.Log("[ObjectPoolManager] Pools successfully cleaned and rebuilt for the new scene.");
        }

        private void InitializePools()
        {
            _poolDictionary = new Dictionary<string, Queue<GameObject>>();
            _prefabDictionary = new Dictionary<string, GameObject>();

            if (pools != null)
            {
                foreach (Pool pool in pools)
                {
                    if (pool.prefab == null || string.IsNullOrEmpty(pool.key)) continue;

                    string trimmedKey = pool.key.Trim();

                    if (!_prefabDictionary.ContainsKey(trimmedKey))
                    {
                        _prefabDictionary.Add(trimmedKey, pool.prefab);
                    }

                    Queue<GameObject> objectPool = new Queue<GameObject>();

                    for (int i = 0; i < pool.size; i++)
                    {
                        GameObject obj = Instantiate(pool.prefab);
                        obj.SetActive(false);
                        obj.transform.SetParent(transform);
                        objectPool.Enqueue(obj);
                    }

                    if (!_poolDictionary.ContainsKey(trimmedKey))
                    {
                        _poolDictionary.Add(trimmedKey, objectPool);
                    }
                }
            }

            // Auto pre-populate EnemyAlien pools if not already registered
            string[] defaultAlienKeys = new string[] {
                "AlienNormal", "AlienCrawler", "AlienHook", "AlienInvisible", "AlienLeader", "AlienSmart", "AlienSpitter"
            };
            foreach (string alienKey in defaultAlienKeys)
            {
                if (!_poolDictionary.ContainsKey(alienKey))
                {
                    GameObject alienPrefab = AddressableManager.LoadAsset<GameObject>($"Prefabs/Character/{alienKey}");
                    if (alienPrefab != null)
                    {
                        int poolSize = alienKey.Contains("Leader") ? 3 : 10;
                        CreatePool(alienKey, alienPrefab, poolSize);
                    }
                }
            }

            // Auto pre-populate FlamethrowerFireball pool for Legendary Flamethrower RMB skill
            if (!_poolDictionary.ContainsKey("FlamethrowerFireball"))
            {
                GameObject fireballPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/FlamethrowerFireballPrefabs");
                if (fireballPrefab != null)
                {
                    CreatePool("FlamethrowerFireball", fireballPrefab, 10);
                }
            }

            // Auto pre-populate Spitter 3D projectile & impact splash pools (ZombieAcidSpit, AlienBioPlasma, ZombieAcidSplash, AlienPlasmaBurst)
            SpitterProjectileVisual.EnsurePoolsRegistered(this);

            // Pre-warm 2D Stylized Black-Ink Gun & Melee VFX pools (zero first-shot/first-swing allocation spikes)
            StylizedGunVfx.Prewarm();
            StylizedMeleeSlashVfx.Prewarm();
        }

        public bool HasPool(string key)
        {
            if (string.IsNullOrEmpty(key) || _poolDictionary == null) return false;
            return _poolDictionary.ContainsKey(key.Trim());
        }

        public void CreatePool(string key, GameObject prefab, int size = 15)
        {
            if (prefab == null || string.IsNullOrEmpty(key)) return;
            string trimmedKey = key.Trim();

            if (_poolDictionary == null) _poolDictionary = new Dictionary<string, Queue<GameObject>>();
            if (_prefabDictionary == null) _prefabDictionary = new Dictionary<string, GameObject>();

            if (_poolDictionary.ContainsKey(trimmedKey)) return;

            _prefabDictionary[trimmedKey] = prefab;
            Queue<GameObject> objectPool = new Queue<GameObject>();

            for (int i = 0; i < size; i++)
            {
                GameObject obj = Instantiate(prefab);
                obj.SetActive(false);
                obj.transform.SetParent(transform);
                objectPool.Enqueue(obj);
            }

            _poolDictionary.Add(trimmedKey, objectPool);
            Debug.Log($"[ObjectPoolManager] Successfully created pool '{trimmedKey}' (Size: {size}).");
        }

        public GameObject SpawnFromPool(string key, Vector3 position, Quaternion rotation)
        {
            if (string.IsNullOrEmpty(key)) return null;
            
            string trimmedKey = key.Trim();
            if (trimmedKey.Equals("PistalFlash", System.StringComparison.OrdinalIgnoreCase))
            {
                trimmedKey = "PistolFlash";
            }

            if (_poolDictionary == null || !_poolDictionary.ContainsKey(trimmedKey))
            {
                // Auto-fallback check: Try loading from Addressables (or Resources fallback) Prefabs/Item/{trimmedKey} or BoltPrefabs
                GameObject loadedPrefab = AddressableManager.LoadAsset<GameObject>($"Prefabs/Item/{trimmedKey}");
                if (loadedPrefab == null && trimmedKey.Equals("Bolt001", System.StringComparison.OrdinalIgnoreCase))
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/BoltPrefabs");
                }
                if (loadedPrefab == null && trimmedKey.Equals("FlamethrowerFireball", System.StringComparison.OrdinalIgnoreCase))
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/FlamethrowerFireballPrefabs");
                }
                if (loadedPrefab == null)
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>($"Prefabs/Character/{trimmedKey}");
                }

                if (loadedPrefab != null)
                {
                    int fallbackPoolSize = trimmedKey.Contains("Leader") ? 3 : 15;
                    CreatePool(trimmedKey, loadedPrefab, fallbackPoolSize);
                }
                else
                {
                    Debug.LogWarning($"[ObjectPoolManager] Pool with key '{trimmedKey}' does not exist or has not been initialized.");
                    return null;
                }
            }

            Queue<GameObject> poolQueue = _poolDictionary[trimmedKey];
            GameObject objectToSpawn;

            // Dynamically grow the pool if it runs out of items
            if (poolQueue.Count == 0)
            {
                if (_prefabDictionary.TryGetValue(trimmedKey, out GameObject prefab))
                {
                    objectToSpawn = Instantiate(prefab);
                }
                else
                {
                    return null;
                }
            }
            else
            {
                objectToSpawn = poolQueue.Dequeue();
            }

            objectToSpawn.transform.SetPositionAndRotation(position, rotation);
            objectToSpawn.SetActive(true);

            return objectToSpawn;
        }

        public void ReturnToPool(string key, GameObject obj)
        {
            if (string.IsNullOrEmpty(key))
            {
                Destroy(obj);
                return;
            }

            string trimmedKey = key.Trim();
            if (trimmedKey.Equals("PistalFlash", System.StringComparison.OrdinalIgnoreCase))
            {
                trimmedKey = "PistolFlash";
            }

            if (_poolDictionary == null || !_poolDictionary.ContainsKey(trimmedKey))
            {
                Debug.LogWarning($"[ObjectPoolManager] Pool with key '{trimmedKey}' does not exist. Destroying object instead.");
                Destroy(obj);
                return;
            }

            obj.SetActive(false);
            obj.transform.SetParent(transform);
            _poolDictionary[trimmedKey].Enqueue(obj);
        }
    }
}
