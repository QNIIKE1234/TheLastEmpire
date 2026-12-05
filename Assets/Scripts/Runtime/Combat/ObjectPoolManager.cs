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

        private static string NormalizePoolKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            string trimmedKey = key.Trim();
            if (trimmedKey.Equals("PistalFlash", System.StringComparison.OrdinalIgnoreCase))
            {
                return "PistolFlash";
            }
            if (trimmedKey.Equals("Bullet", System.StringComparison.OrdinalIgnoreCase) ||
                trimmedKey.Equals("BulletPrefabs", System.StringComparison.OrdinalIgnoreCase))
            {
                return "Bullet001";
            }
            return trimmedKey;
        }

        private static void PrewarmInstanceIfProjectile(GameObject obj, string normalizedKey)
        {
            if (obj == null) return;
            Projectile proj = obj.GetComponent<Projectile>();
            if (proj != null)
            {
                if (!string.IsNullOrEmpty(normalizedKey))
                {
                    proj.PoolKey = normalizedKey;
                }
                proj.PrewarmPooledVisuals();
            }
        }

        private void InitializePools()
        {
            _poolDictionary = new Dictionary<string, Queue<GameObject>>();
            _prefabDictionary = new Dictionary<string, GameObject>();

            // Pre-warm 2D Stylized Black-Ink Gun, Melee, Flamethrower & Blood VFX pools first so shared meshes/materials
            // are ready when gun bullet pools are instantiated below (zero first-shot/first-hit allocation spikes)
            StylizedGunVfx.Prewarm();
            StylizedMeleeSlashVfx.Prewarm();
            FlamethrowerConeVfx.Prewarm();
            StylizedBloodVfx.Prewarm();

            if (pools != null)
            {
                foreach (Pool pool in pools)
                {
                    if (pool.prefab == null || string.IsNullOrEmpty(pool.key)) continue;

                    string trimmedKey = NormalizePoolKey(pool.key);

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
                        PrewarmInstanceIfProjectile(obj, trimmedKey);
                        objectPool.Enqueue(obj);
                    }

                    if (!_poolDictionary.ContainsKey(trimmedKey))
                    {
                        _poolDictionary.Add(trimmedKey, objectPool);
                    }
                }
            }

            // Guarantee core gun & weapon projectile pools exist and have enough prewarmed capacity for Co-op bursts
            EnsurePrewarmedProjectilePool("Bullet001", "Prefabs/Item/BulletPrefabs", 48);
            EnsurePrewarmedProjectilePool("Bolt001", "Prefabs/Item/BoltPrefabs", 20);
            EnsurePrewarmedProjectilePool("ThrowingWeapon", "Prefabs/Item/ThrowingWeaponPrefabs", 15);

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
            EnsurePrewarmedProjectilePool("FlamethrowerFireball", "Prefabs/Item/FlamethrowerFireballPrefabs", 10);

            // Auto pre-populate Spitter 3D projectile & impact splash pools (ZombieAcidSpit, AlienBioPlasma, ZombieAcidSplash, AlienPlasmaBurst)
            SpitterProjectileVisual.EnsurePoolsRegistered(this);
        }

        private void EnsurePrewarmedProjectilePool(string poolKey, string addressablePath, int minSize)
        {
            string normalizedKey = NormalizePoolKey(poolKey);
            if (_poolDictionary.TryGetValue(normalizedKey, out Queue<GameObject> existingQueue))
            {
                if (existingQueue.Count < minSize && _prefabDictionary.TryGetValue(normalizedKey, out GameObject existingPrefab) && existingPrefab != null)
                {
                    int toAdd = minSize - existingQueue.Count;
                    for (int i = 0; i < toAdd; i++)
                    {
                        GameObject obj = Instantiate(existingPrefab);
                        obj.SetActive(false);
                        obj.transform.SetParent(transform);
                        PrewarmInstanceIfProjectile(obj, normalizedKey);
                        existingQueue.Enqueue(obj);
                    }
                }
                return;
            }

            GameObject loadedPrefab = AddressableManager.LoadAsset<GameObject>(addressablePath);
            if (loadedPrefab != null)
            {
                CreatePool(normalizedKey, loadedPrefab, minSize);
            }
        }

        public bool HasPool(string key)
        {
            if (string.IsNullOrEmpty(key) || _poolDictionary == null) return false;
            return _poolDictionary.ContainsKey(NormalizePoolKey(key));
        }

        public void CreatePool(string key, GameObject prefab, int size = 15)
        {
            if (prefab == null || string.IsNullOrEmpty(key)) return;
            string trimmedKey = NormalizePoolKey(key);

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
                PrewarmInstanceIfProjectile(obj, trimmedKey);
                objectPool.Enqueue(obj);
            }

            _poolDictionary.Add(trimmedKey, objectPool);
            Debug.Log($"[ObjectPoolManager] Successfully created pool '{trimmedKey}' (Size: {size}).");
        }

        public GameObject SpawnFromPool(string key, Vector3 position, Quaternion rotation)
        {
            if (string.IsNullOrEmpty(key)) return null;

            string trimmedKey = NormalizePoolKey(key);

            if (_poolDictionary == null || !_poolDictionary.ContainsKey(trimmedKey))
            {
                // Auto-fallback check: Try loading from Addressables (or Resources fallback) Prefabs/Item/{trimmedKey} or known projectile prefabs
                GameObject loadedPrefab = null;
                if (trimmedKey.Equals("Bullet001", System.StringComparison.OrdinalIgnoreCase))
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/BulletPrefabs");
                }
                else if (trimmedKey.Equals("Bolt001", System.StringComparison.OrdinalIgnoreCase))
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/BoltPrefabs");
                }
                else if (trimmedKey.Equals("ThrowingWeapon", System.StringComparison.OrdinalIgnoreCase))
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/ThrowingWeaponPrefabs");
                }
                else if (trimmedKey.Equals("FlamethrowerFireball", System.StringComparison.OrdinalIgnoreCase))
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>("Prefabs/Item/FlamethrowerFireballPrefabs");
                }

                if (loadedPrefab == null)
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>($"Prefabs/Item/{trimmedKey}");
                }
                if (loadedPrefab == null)
                {
                    loadedPrefab = AddressableManager.LoadAsset<GameObject>($"Prefabs/Character/{trimmedKey}");
                }

                if (loadedPrefab != null)
                {
                    int fallbackPoolSize = trimmedKey.Contains("Leader") ? 3 : (trimmedKey.Equals("Bullet001", System.StringComparison.OrdinalIgnoreCase) ? 48 : 15);
                    CreatePool(trimmedKey, loadedPrefab, fallbackPoolSize);
                }
                else
                {
                    Debug.LogWarning($"[ObjectPoolManager] Pool with key '{trimmedKey}' does not exist or has not been initialized.");
                    return null;
                }
            }

            Queue<GameObject> poolQueue = _poolDictionary[trimmedKey];
            GameObject objectToSpawn = null;

            while (poolQueue.Count > 0 && objectToSpawn == null)
            {
                objectToSpawn = poolQueue.Dequeue();
            }

            // Dynamically grow the pool if it runs out of items
            if (objectToSpawn == null)
            {
                if (_prefabDictionary.TryGetValue(trimmedKey, out GameObject prefab) && prefab != null)
                {
                    objectToSpawn = Instantiate(prefab);
                    PrewarmInstanceIfProjectile(objectToSpawn, trimmedKey);
                }
                else
                {
                    return null;
                }
            }

            objectToSpawn.transform.SetPositionAndRotation(position, rotation);
            objectToSpawn.SetActive(true);

            return objectToSpawn;
        }

        public void ReturnToPool(string key, GameObject obj)
        {
            if (obj == null) return;

            if (string.IsNullOrEmpty(key))
            {
                Destroy(obj);
                return;
            }

            string trimmedKey = NormalizePoolKey(key);

            if (_poolDictionary == null || !_poolDictionary.ContainsKey(trimmedKey))
            {
                Debug.LogWarning($"[ObjectPoolManager] Pool with key '{trimmedKey}' does not exist. Destroying object instead.");
                Destroy(obj);
                return;
            }

            // Prevent duplicate enqueue if DeactivateProjectile is invoked twice in the same physics frame
            if (!obj.activeSelf && obj.transform.parent == transform)
            {
                return;
            }

            obj.SetActive(false);
            obj.transform.SetParent(transform);
            _poolDictionary[trimmedKey].Enqueue(obj);
        }
    }
}
