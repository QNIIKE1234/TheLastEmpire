using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace TheLastEmpire
{
    /// <summary>
    /// Runtime Performance & Leak Diagnostics Overlay toggled by pressing [F6].
    /// Auto-initializes across all scenes with zero overhead while hidden.
    /// Tracks FPS, 1% Low, Frame Time sparkline, Main/Render thread ms, Draw Calls, Batches,
    /// Triangles, Shadow Casters, GC Alloc/frame, Memory, and live Scene/Entity counts with
    /// baseline delta tracking + Top Object Leak Scanner + Copy Snapshot to clipboard.
    /// </summary>
    public class PerformanceMonitorRuntime : MonoBehaviour
    {
        public static PerformanceMonitorRuntime Instance { get; private set; }

        private const int HistoryCapacity = 120;
        private const float EntitySampleInterval = 2.5f;
        private const float SparklineUpdateInterval = 0.15f;
        private float _sparklineTimer = 0f;

        private bool _isVisible = false;
        private bool _compactMode = false;
        private Rect _windowRect = new Rect(0f, 52f, 410f, 540f);
        private bool _windowRectInitialized = false;

        // Frame timing ring buffer
        private readonly float[] _frameMsHistory = new float[HistoryCapacity];
        private readonly float[] _sortedScratch = new float[HistoryCapacity];
        private int _historyIndex = 0;
        private int _historyCount = 0;
        private float _smoothedFps = 60f;
        private float _avgFrameMs = 16.6f;
        private float _maxFrameMs = 16.6f;
        private float _onePercentLowFps = 60f;

        // GC collection counters
        private int _gc0Total;
        private int _gc1Total;
        private int _gc2Total;
        private int _gc0Baseline;
        private int _gc1Baseline;
        private int _gc2Baseline;

        // ProfilerRecorders (started only while overlay is visible)
        private bool _recordersActive = false;
        private ProfilerRecorder _mainThreadTime;
        private ProfilerRecorder _renderThreadTime;
        private ProfilerRecorder _scriptUpdateTime;
        private ProfilerRecorder _fixedUpdateTime;
        private ProfilerRecorder _cameraRenderTime;
        private ProfilerRecorder _gpuWaitTime;
        private ProfilerRecorder _physicsTime;
        private ProfilerRecorder _canvasUpdateTime;
        private ProfilerRecorder _particlesTime;
        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _triangles;
        private ProfilerRecorder _vertices;
        private ProfilerRecorder _shadowCasters;
        private ProfilerRecorder _gcAllocBytes;
        private ProfilerRecorder _systemUsedMem;
        private ProfilerRecorder _totalReservedMem;

        // Cached 1 Hz entity/scene snapshot
        private float _entitySampleTimer = 0f;
        private EntitySnapshot _currentSnap;
        private EntitySnapshot _baselineSnap;
        private bool _hasBaseline = false;

        // Manual Top-Objects Leak Scanner result
        private readonly List<string> _topObjectLines = new List<string>();
        private readonly List<string> _topComponentLines = new List<string>();
        private bool _showLeakScan = false;
        private string _toastText = "";
        private float _toastTimer = 0f;

        // Reusable GUI resources (zero per-frame texture allocations)
        private Texture2D _graphTex;
        private Color32[] _graphPixels;
        private const int GraphW = 240;
        private const int GraphH = 44;
        private Texture2D _bgTex;
        private Texture2D _barTex;
        private GUIStyle _windowStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _monoStyle;
        private GUIStyle _buttonStyle;
        private bool _stylesReady = false;

        private struct EntitySnapshot
        {
            public int enemiesActive;
            public int enemiesTotal;
            public int projectilesActive;
            public int collectiblesActive;
            public int buildingsActive;
            public int npcsActive;
            public int pooledParticlesActive;
            public int particleSystemsPlaying;
            public int particleSystemsTotal;
            public int lightsTotal;
            public int shadowLights;
            public int meshRenderers;
            public int skinnedRenderers;
            public int colliders;
            public int rigidbodies;
            public int audioSourcesPlaying;
            public int canvases;
            public int totalTransforms;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance != null) return;

            GameObject go = new GameObject("[PerformanceMonitor_F6]");
            DontDestroyOnLoad(go);
            go.AddComponent<PerformanceMonitorRuntime>();
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            StopRecorders();
            if (_graphTex != null) Destroy(_graphTex);
            if (_bgTex != null) Destroy(_bgTex);
            if (_barTex != null) Destroy(_barTex);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame)
            {
                ToggleOverlay();
            }

            if (!_isVisible) return;

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toastText = "";
            }

            // Record unscaled frame time
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            float ms = dt * 1000f;
            _frameMsHistory[_historyIndex] = ms;
            _historyIndex = (_historyIndex + 1) % HistoryCapacity;
            if (_historyCount < HistoryCapacity) _historyCount++;

            float instantFps = 1f / dt;
            _smoothedFps = Mathf.Lerp(_smoothedFps, instantFps, Mathf.Clamp01(dt * 8f));

            UpdateFrameStats();

            _gc0Total = GC.CollectionCount(0);
            _gc1Total = GC.CollectionCount(1);
            _gc2Total = GC.CollectionCount(2);

            _entitySampleTimer -= dt;
            if (_entitySampleTimer <= 0f)
            {
                _entitySampleTimer = EntitySampleInterval;
                SampleSceneEntities();
                if (!_hasBaseline)
                {
                    CaptureBaseline();
                }
            }

            if (!_compactMode)
            {
                _sparklineTimer -= dt;
                if (_sparklineTimer <= 0f)
                {
                    _sparklineTimer = SparklineUpdateInterval;
                    UpdateSparklineTexture();
                }
            }
        }

        public void ToggleOverlay()
        {
            _isVisible = !_isVisible;
            if (_isVisible)
            {
                StartRecorders();
                _historyIndex = 0;
                _historyCount = 0;
                _entitySampleTimer = 0f;
                SampleSceneEntities();
                if (!_hasBaseline)
                {
                    CaptureBaseline();
                }
                if (!_windowRectInitialized)
                {
                    _windowRect.x = Mathf.Max(12f, Screen.width - _windowRect.width - 14f);
                    _windowRect.y = 48f;
                    _windowRectInitialized = true;
                }
            }
            else
            {
                StopRecorders();
            }
        }

        private void StartRecorders()
        {
            if (_recordersActive) return;
            _recordersActive = true;

            _mainThreadTime = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            _renderThreadTime = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Render Thread", 15);
            _scriptUpdateTime = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate", 15);
            _fixedUpdateTime = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "FixedBehaviourUpdate", 15);
            _cameraRenderTime = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Camera.Render", 15);
            _gpuWaitTime = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread", 15);
            _physicsTime = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Processing", 15);
            _canvasUpdateTime = ProfilerRecorder.StartNew(ProfilerCategory.Gui, "Canvas.SendWillRenderCanvases", 15);
            _particlesTime = ProfilerRecorder.StartNew(ProfilerCategory.Particles, "ParticleSystem.Update", 15);
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _vertices = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            _shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            _gcAllocBytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 15);
            _systemUsedMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            _totalReservedMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
        }

        private void StopRecorders()
        {
            if (!_recordersActive) return;
            _recordersActive = false;

            DisposeRecorder(ref _mainThreadTime);
            DisposeRecorder(ref _renderThreadTime);
            DisposeRecorder(ref _scriptUpdateTime);
            DisposeRecorder(ref _fixedUpdateTime);
            DisposeRecorder(ref _cameraRenderTime);
            DisposeRecorder(ref _gpuWaitTime);
            DisposeRecorder(ref _physicsTime);
            DisposeRecorder(ref _canvasUpdateTime);
            DisposeRecorder(ref _particlesTime);
            DisposeRecorder(ref _drawCalls);
            DisposeRecorder(ref _batches);
            DisposeRecorder(ref _setPassCalls);
            DisposeRecorder(ref _triangles);
            DisposeRecorder(ref _vertices);
            DisposeRecorder(ref _shadowCasters);
            DisposeRecorder(ref _gcAllocBytes);
            DisposeRecorder(ref _systemUsedMem);
            DisposeRecorder(ref _totalReservedMem);
        }

        private static void DisposeRecorder(ref ProfilerRecorder recorder)
        {
            if (recorder.Valid) recorder.Dispose();
        }

        private void UpdateFrameStats()
        {
            if (_historyCount <= 0) return;

            float sum = 0f;
            float max = 0f;
            for (int i = 0; i < _historyCount; i++)
            {
                float v = _frameMsHistory[i];
                _sortedScratch[i] = v;
                sum += v;
                if (v > max) max = v;
            }

            _avgFrameMs = sum / _historyCount;
            _maxFrameMs = max;

            Array.Sort(_sortedScratch, 0, _historyCount);
            int p99Index = Mathf.Clamp(Mathf.FloorToInt((_historyCount - 1) * 0.99f), 0, _historyCount - 1);
            float p99Ms = Mathf.Max(0.1f, _sortedScratch[p99Index]);
            _onePercentLowFps = 1000f / p99Ms;
        }

        private void SampleSceneEntities()
        {
            EntitySnapshot snap = default;

            BaseEnemyAI[] allEnemies = FindObjectsByType<BaseEnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            snap.enemiesTotal = allEnemies.Length;
            for (int i = 0; i < allEnemies.Length; i++)
            {
                if (allEnemies[i] != null && allEnemies[i].gameObject.activeInHierarchy) snap.enemiesActive++;
            }

            snap.projectilesActive = FindObjectsByType<Projectile>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.collectiblesActive = CollectibleItem.ActiveCollectibles.Count;
            snap.buildingsActive = FindObjectsByType<BuildingObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.npcsActive = NPCController.ActiveNPCs.Count;
            snap.pooledParticlesActive = FindObjectsByType<PooledParticle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;

            ParticleSystem[] particles = FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            snap.particleSystemsTotal = particles.Length;
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] != null && particles[i].isPlaying) snap.particleSystemsPlaying++;
            }

            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].enabled)
                {
                    snap.lightsTotal++;
                    if (lights[i].shadows != LightShadows.None) snap.shadowLights++;
                }
            }

            snap.meshRenderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.skinnedRenderers = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.colliders = FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.rigidbodies = FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;

            AudioSource[] audios = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < audios.Length; i++)
            {
                if (audios[i] != null && audios[i].isPlaying) snap.audioSourcesPlaying++;
            }

            snap.canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.totalTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            _currentSnap = snap;
        }

        private void CaptureBaseline()
        {
            _baselineSnap = _currentSnap;
            _gc0Baseline = GC.CollectionCount(0);
            _gc1Baseline = GC.CollectionCount(1);
            _gc2Baseline = GC.CollectionCount(2);
            _hasBaseline = true;
            ShowToast("Baseline captured!");
        }

        private void RunTopObjectLeakScan()
        {
            _topObjectLines.Clear();
            _topComponentLines.Clear();

            Dictionary<string, int> nameCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                string key = NormalizeCloneName(t.name);
                if (nameCounts.TryGetValue(key, out int c)) nameCounts[key] = c + 1;
                else nameCounts[key] = 1;
            }

            List<KeyValuePair<string, int>> sortedNames = new List<KeyValuePair<string, int>>(nameCounts);
            sortedNames.Sort((a, b) => b.Value.CompareTo(a.Value));
            int nameLimit = Mathf.Min(10, sortedNames.Count);
            for (int i = 0; i < nameLimit; i++)
            {
                _topObjectLines.Add($"{sortedNames[i].Value,5}x  {sortedNames[i].Key}");
            }

            Dictionary<string, int> compCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                MonoBehaviour mb = allBehaviours[i];
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (compCounts.TryGetValue(typeName, out int c)) compCounts[typeName] = c + 1;
                else compCounts[typeName] = 1;
            }

            List<KeyValuePair<string, int>> sortedComps = new List<KeyValuePair<string, int>>(compCounts);
            sortedComps.Sort((a, b) => b.Value.CompareTo(a.Value));
            int compLimit = Mathf.Min(8, sortedComps.Count);
            for (int i = 0; i < compLimit; i++)
            {
                _topComponentLines.Add($"{sortedComps[i].Value,5}x  {sortedComps[i].Key}");
            }

            _showLeakScan = true;
            ShowToast($"Scanned {allTransforms.Length} transforms / {allBehaviours.Length} active scripts");
        }

        private static string NormalizeCloneName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "(unnamed)";
            string s = raw.Replace("(Clone)", "").Trim();
            int paren = s.LastIndexOf(" (", StringComparison.Ordinal);
            if (paren > 0 && s.EndsWith(")"))
            {
                s = s.Substring(0, paren).Trim();
            }
            return s;
        }

        private string BuildClipboardReport()
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine("=== PERFORMANCE SNAPSHOT (F6) ===");
            sb.AppendLine($"Scene: {SceneManager.GetActiveScene().name} | Time: {Time.realtimeSinceStartup:F1}s | Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            if (WorldMapManager.Instance != null && WorldMapManager.Instance.IsWorldInitialized)
            {
                sb.AppendLine($"Stage: ({WorldMapManager.Instance.CurrentPlayerX}, {WorldMapManager.Instance.CurrentPlayerY})");
            }
            sb.AppendLine($"FPS: {_smoothedFps:F1} | 1% Low: {_onePercentLowFps:F1} | Frame Avg: {_avgFrameMs:F2} ms | Max Spike: {_maxFrameMs:F2} ms");
            sb.AppendLine($"Main Thread: {GetRecorderAverageMs(_mainThreadTime):F2} ms | Render Thread: {GetRecorderAverageMs(_renderThreadTime):F2} ms");
            sb.AppendLine($"CPU Breakdown: Update={GetRecorderAverageMs(_scriptUpdateTime):F2}ms | Fixed={GetRecorderAverageMs(_fixedUpdateTime):F2}ms | Render={GetRecorderAverageMs(_cameraRenderTime):F2}ms | GPUWait={GetRecorderAverageMs(_gpuWaitTime):F2}ms | Physics={GetRecorderAverageMs(_physicsTime):F2}ms | UI={GetRecorderAverageMs(_canvasUpdateTime):F2}ms | VFX={GetRecorderAverageMs(_particlesTime):F2}ms");
            sb.AppendLine($"DrawCalls: {GetRecorderLast(_drawCalls)} | Batches: {GetRecorderLast(_batches)} | SetPass: {GetRecorderLast(_setPassCalls)} | ShadowCasters: {GetRecorderLast(_shadowCasters)}");
            sb.AppendLine($"Tris: {GetRecorderLast(_triangles) / 1000f:F1}k | Verts: {GetRecorderLast(_vertices) / 1000f:F1}k");
            sb.AppendLine($"GC Alloc/Frame: {GetRecorderAverage(_gcAllocBytes) / 1024f:F1} KB | GC Counts: G0={_gc0Total}(+{_gc0Total - _gc0Baseline}) G1={_gc1Total}(+{_gc1Total - _gc1Baseline}) G2={_gc2Total}(+{_gc2Total - _gc2Baseline})");
            sb.AppendLine($"Memory: Managed={Profiler.GetMonoUsedSizeLong() / (1024f * 1024f):F1} MB | UnityAlloc={Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f):F1} MB | Reserved={GetRecorderLast(_totalReservedMem) / (1024f * 1024f):F1} MB | System={GetRecorderLast(_systemUsedMem) / (1024f * 1024f):F1} MB");
            sb.AppendLine("--- ENTITIES (Current / Delta vs Baseline) ---");
            sb.AppendLine($"Transforms: {_currentSnap.totalTransforms} ({FormatDeltaPlain(_currentSnap.totalTransforms - _baselineSnap.totalTransforms)})");
            sb.AppendLine($"Enemies: {_currentSnap.enemiesActive}/{_currentSnap.enemiesTotal} ({FormatDeltaPlain(_currentSnap.enemiesTotal - _baselineSnap.enemiesTotal)}) | Projectiles: {_currentSnap.projectilesActive} | Collectibles: {_currentSnap.collectiblesActive}");
            sb.AppendLine($"Buildings: {_currentSnap.buildingsActive} | NPCs: {_currentSnap.npcsActive} | PooledVFX: {_currentSnap.pooledParticlesActive}");
            sb.AppendLine($"Particles: {_currentSnap.particleSystemsPlaying}/{_currentSnap.particleSystemsTotal} | Lights: {_currentSnap.lightsTotal} (Shadows: {_currentSnap.shadowLights})");
            sb.AppendLine($"Renderers: Mesh={_currentSnap.meshRenderers} Skinned={_currentSnap.skinnedRenderers} | Colliders={_currentSnap.colliders} | Rigidbodies={_currentSnap.rigidbodies} | AudioPlaying={_currentSnap.audioSourcesPlaying} | Canvases={_currentSnap.canvases}");

            if (_topObjectLines.Count > 0)
            {
                sb.AppendLine("--- TOP GAMEOBJECTS ---");
                for (int i = 0; i < _topObjectLines.Count; i++) sb.AppendLine(_topObjectLines[i]);
            }
            if (_topComponentLines.Count > 0)
            {
                sb.AppendLine("--- TOP ACTIVE MONOBEHAVIOURS ---");
                for (int i = 0; i < _topComponentLines.Count; i++) sb.AppendLine(_topComponentLines[i]);
            }

            return sb.ToString();
        }

        private void ShowToast(string msg)
        {
            _toastText = msg;
            _toastTimer = 2.5f;
        }

        // =========================================================================
        //  OnGUI Rendering (Zero-setup draggable overlay)
        // =========================================================================

        private void EnsureStyles()
        {
            if (_stylesReady && _bgTex != null && _graphTex != null) return;

            _bgTex = MakeSolidTex(new Color(0.06f, 0.06f, 0.09f, 0.90f));
            _barTex = MakeSolidTex(new Color(0.14f, 0.14f, 0.20f, 0.95f));

            _graphTex = new Texture2D(GraphW, GraphH, TextureFormat.RGBA32, false);
            _graphTex.filterMode = FilterMode.Point;
            _graphPixels = new Color32[GraphW * GraphH];

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _bgTex;
            _windowStyle.padding = new RectOffset(10, 10, 8, 10);

            _headerStyle = new GUIStyle(GUI.skin.label);
            _headerStyle.fontSize = 12;
            _headerStyle.fontStyle = FontStyle.Bold;
            _headerStyle.richText = true;
            _headerStyle.normal.textColor = new Color(1f, 0.84f, 0.25f, 1f);

            _labelStyle = new GUIStyle(GUI.skin.label);
            _labelStyle.fontSize = 11;
            _labelStyle.richText = true;
            _labelStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f, 1f);
            _labelStyle.margin = new RectOffset(0, 0, 1, 1);
            _labelStyle.padding = new RectOffset(0, 0, 0, 0);

            _monoStyle = new GUIStyle(_labelStyle);
            _monoStyle.fontSize = 11;

            _buttonStyle = new GUIStyle(GUI.skin.button);
            _buttonStyle.fontSize = 11;
            _buttonStyle.fontStyle = FontStyle.Bold;

            _stylesReady = true;
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void UpdateSparklineTexture()
        {
            if (_graphTex == null || _graphPixels == null) return;

            Color32 bg = new Color32(18, 20, 28, 255);
            Color32 line60 = new Color32(45, 75, 55, 255); // 16.6ms line
            Color32 line30 = new Color32(95, 55, 40, 255); // 33.3ms line

            for (int i = 0; i < _graphPixels.Length; i++) _graphPixels[i] = bg;

            const float maxGraphMs = 50f;
            int y60 = Mathf.Clamp(Mathf.RoundToInt((16.67f / maxGraphMs) * (GraphH - 1)), 0, GraphH - 1);
            int y30 = Mathf.Clamp(Mathf.RoundToInt((33.33f / maxGraphMs) * (GraphH - 1)), 0, GraphH - 1);

            for (int x = 0; x < GraphW; x++)
            {
                _graphPixels[y60 * GraphW + x] = line60;
                _graphPixels[y30 * GraphW + x] = line30;
            }

            int start = _historyCount < HistoryCapacity ? 0 : _historyIndex;
            int barW = Mathf.Max(1, GraphW / HistoryCapacity);

            for (int i = 0; i < _historyCount; i++)
            {
                int idx = (start + i) % HistoryCapacity;
                float ms = _frameMsHistory[idx];
                int h = Mathf.Clamp(Mathf.RoundToInt((ms / maxGraphMs) * (GraphH - 1)), 1, GraphH - 1);

                Color32 col;
                if (ms <= 17.5f) col = new Color32(74, 222, 128, 255);       // Green >= 57 fps
                else if (ms <= 33.5f) col = new Color32(250, 204, 21, 255);  // Yellow 30-57 fps
                else col = new Color32(248, 113, 113, 255);                  // Red < 30 fps

                int x0 = i * barW;
                for (int dx = 0; dx < barW && (x0 + dx) < GraphW; dx++)
                {
                    int x = x0 + dx;
                    for (int y = 0; y <= h; y++)
                    {
                        _graphPixels[y * GraphW + x] = col;
                    }
                }
            }

            _graphTex.SetPixels32(_graphPixels);
            _graphTex.Apply(false);
        }

        private void OnGUI()
        {
            if (!_isVisible) return;
            EnsureStyles();

            if (_compactMode)
            {
                DrawCompactBar();
                return;
            }

            float targetHeight = _showLeakScan ? 745f : 505f;
            _windowRect.width = 415f;
            _windowRect.height = Mathf.Min(targetHeight, Screen.height - 24f);
            _windowRect.x = Mathf.Clamp(_windowRect.x, 4f, Mathf.Max(4f, Screen.width - _windowRect.width - 4f));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 4f, Mathf.Max(4f, Screen.height - _windowRect.height - 4f));

            _windowRect = GUI.Window(60606, _windowRect, DrawFullWindow, GUIContent.none, _windowStyle);
        }

        private void DrawCompactBar()
        {
            float w = 470f;
            float h = 30f;
            Rect r = new Rect(Mathf.Max(8f, Screen.width - w - 14f), 46f, w, h);
            GUI.Box(r, GUIContent.none, _windowStyle);

            string fpsCol = GetFpsColorHex(_smoothedFps);
            float mainMs = GetRecorderAverageMs(_mainThreadTime);
            long draws = GetRecorderLast(_drawCalls);
            float allocMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

            GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 4f, r.width - 16f, r.height - 8f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(
                $"<color={fpsCol}><b>{_smoothedFps:F0} FPS</b></color> ({_avgFrameMs:F1}ms | 1%:{_onePercentLowFps:F0})  " +
                $"CPU:{mainMs:F1}ms  DC:{draws}  Mem:{allocMb:F0}MB",
                _labelStyle);
            if (GUILayout.Button("Full", _buttonStyle, GUILayout.Width(42f), GUILayout.Height(20f)))
            {
                _compactMode = false;
            }
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(22f), GUILayout.Height(20f)))
            {
                ToggleOverlay();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawFullWindow(int windowId)
        {
            // Header bar (draggable)
            GUILayout.BeginHorizontal();
            GUILayout.Label("PERFORMANCE MONITOR  <color=#94A3B8>[F6]</color>", _headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Compact", _buttonStyle, GUILayout.Width(64f), GUILayout.Height(20f)))
            {
                _compactMode = true;
            }
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(22f), GUILayout.Height(20f)))
            {
                ToggleOverlay();
            }
            GUILayout.EndHorizontal();

            // 1. Frame Timing & Sparkline
            string fpsCol = GetFpsColorHex(_smoothedFps);
            string lowCol = GetFpsColorHex(_onePercentLowFps);
            string spikeCol = _maxFrameMs > 33.5f ? "#F87171" : (_maxFrameMs > 18f ? "#FACC15" : "#4ADE80");

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(148f));
            GUILayout.Label($"<size=17><color={fpsCol}><b>{_smoothedFps:F1} FPS</b></color></size>", _labelStyle);
            GUILayout.Label($"1% Low: <color={lowCol}><b>{_onePercentLowFps:F1}</b></color>", _labelStyle);
            GUILayout.Label($"Avg: <b>{_avgFrameMs:F2} ms</b> | Max: <color={spikeCol}><b>{_maxFrameMs:F1} ms</b></color>", _labelStyle);
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            if (_graphTex != null)
            {
                Rect graphRect = GUILayoutUtility.GetRect(GraphW, GraphH, GUILayout.Width(GraphW), GUILayout.Height(GraphH));
                GUI.DrawTexture(graphRect, _graphTex);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            // 2. CPU / Render / Draw Stats
            float mainMs = GetRecorderAverageMs(_mainThreadTime);
            float renderMs = GetRecorderAverageMs(_renderThreadTime);
            long draws = GetRecorderLast(_drawCalls);
            long batches = GetRecorderLast(_batches);
            long setPass = GetRecorderLast(_setPassCalls);
            long tris = GetRecorderLast(_triangles);
            long verts = GetRecorderLast(_vertices);
            long shadowCasters = GetRecorderLast(_shadowCasters);

            GUILayout.Label("<color=#38BDF8><b>RENDER & CPU</b></color>", _labelStyle);
            GUILayout.Label($"Main Thread: <b>{mainMs:F2} ms</b>   |   Render Thread: <b>{renderMs:F2} ms</b>", _labelStyle);
            GUILayout.Label(
                $"Update:<b>{GetRecorderAverageMs(_scriptUpdateTime):F1}</b>  Fixed:<b>{GetRecorderAverageMs(_fixedUpdateTime):F1}</b>  " +
                $"Render:<b>{GetRecorderAverageMs(_cameraRenderTime):F1}</b>  GPUWait:<b>{GetRecorderAverageMs(_gpuWaitTime):F1}</b>",
                _labelStyle);
            GUILayout.Label(
                $"Physics:<b>{GetRecorderAverageMs(_physicsTime):F1}</b>  UI:<b>{GetRecorderAverageMs(_canvasUpdateTime):F1}</b>  " +
                $"VFX:<b>{GetRecorderAverageMs(_particlesTime):F1}</b> ms",
                _labelStyle);
            GUILayout.Label($"DrawCalls: <b>{draws}</b>   |   Batches: <b>{batches}</b>   |   SetPass: <b>{setPass}</b>", _labelStyle);
            GUILayout.Label($"Tris: <b>{tris / 1000f:F1}k</b>   |   Verts: <b>{verts / 1000f:F1}k</b>   |   ShadowCasters: <b>{shadowCasters}</b>", _labelStyle);

            GUILayout.Space(4f);

            // 3. GC & Memory
            float gcKb = (float)(GetRecorderAverage(_gcAllocBytes) / 1024d);
            string gcCol = gcKb > 64f ? "#F87171" : (gcKb > 16f ? "#FACC15" : "#4ADE80");
            float monoMb = Profiler.GetMonoUsedSizeLong() / (1024f * 1024f);
            float unityAllocMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            float sysMb = GetRecorderLast(_systemUsedMem) / (1024f * 1024f);

            GUILayout.Label("<color=#C084FC><b>MEMORY & GC</b></color>", _labelStyle);
            GUILayout.Label($"GC Alloc/Frame: <color={gcCol}><b>{gcKb:F1} KB</b></color>   |   GC: G0={_gc0Total - _gc0Baseline} G1={_gc1Total - _gc1Baseline} G2={_gc2Total - _gc2Baseline}", _labelStyle);
            GUILayout.Label($"Managed: <b>{monoMb:F1} MB</b>   |   Unity: <b>{unityAllocMb:F1} MB</b>   |   Sys: <b>{sysMb:F0} MB</b>", _labelStyle);

            GUILayout.Space(4f);

            // 4. Scene & Entity Counts (+ Delta since baseline)
            string stageStr = "";
            if (WorldMapManager.Instance != null && WorldMapManager.Instance.IsWorldInitialized)
            {
                stageStr = $"  Stage({WorldMapManager.Instance.CurrentPlayerX},{WorldMapManager.Instance.CurrentPlayerY})";
            }
            GUILayout.Label($"<color=#FBBF24><b>SCENE ENTITIES (1 Hz)</b></color>  <color=#94A3B8>{SceneManager.GetActiveScene().name}{stageStr}</color>", _labelStyle);
            GUILayout.Label(
                $"Transforms: <b>{_currentSnap.totalTransforms}</b>{FormatDeltaRich(_currentSnap.totalTransforms - _baselineSnap.totalTransforms)}   |   " +
                $"Canvases: <b>{_currentSnap.canvases}</b>",
                _labelStyle);
            GUILayout.Label(
                $"Enemies: <b>{_currentSnap.enemiesActive}/{_currentSnap.enemiesTotal}</b>{FormatDeltaRich(_currentSnap.enemiesTotal - _baselineSnap.enemiesTotal)}   |   " +
                $"Projectiles: <b>{_currentSnap.projectilesActive}</b>   |   Drops: <b>{_currentSnap.collectiblesActive}</b>",
                _labelStyle);
            GUILayout.Label(
                $"Buildings: <b>{_currentSnap.buildingsActive}</b>{FormatDeltaRich(_currentSnap.buildingsActive - _baselineSnap.buildingsActive)}   |   " +
                $"NPCs: <b>{_currentSnap.npcsActive}</b>   |   PooledVFX: <b>{_currentSnap.pooledParticlesActive}</b>",
                _labelStyle);
            GUILayout.Label(
                $"Particles: <b>{_currentSnap.particleSystemsPlaying}/{_currentSnap.particleSystemsTotal}</b>{FormatDeltaRich(_currentSnap.particleSystemsTotal - _baselineSnap.particleSystemsTotal)}   |   " +
                $"Lights: <b>{_currentSnap.lightsTotal}</b> (Shdw:{_currentSnap.shadowLights})",
                _labelStyle);
            GUILayout.Label(
                $"MeshRend: <b>{_currentSnap.meshRenderers}</b>{FormatDeltaRich(_currentSnap.meshRenderers - _baselineSnap.meshRenderers)}   |   " +
                $"Skinned: <b>{_currentSnap.skinnedRenderers}</b>   |   Colliders: <b>{_currentSnap.colliders}</b>",
                _labelStyle);
            GUILayout.Label(
                $"Rigidbodies: <b>{_currentSnap.rigidbodies}</b>   |   Audio Playing: <b>{_currentSnap.audioSourcesPlaying}</b>",
                _labelStyle);

            GUILayout.Space(6f);

            // 5. Action Buttons
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Scan Top Objects", _buttonStyle, GUILayout.Height(24f)))
            {
                RunTopObjectLeakScan();
            }
            if (GUILayout.Button("Set Baseline", _buttonStyle, GUILayout.Height(24f)))
            {
                CaptureBaseline();
            }
            if (GUILayout.Button("Copy Report", _buttonStyle, GUILayout.Height(24f)))
            {
                if (_topObjectLines.Count == 0) RunTopObjectLeakScan();
                GUIUtility.systemCopyBuffer = BuildClipboardReport();
                ShowToast("Copied snapshot to clipboard!");
            }
            if (GUILayout.Button("GC", _buttonStyle, GUILayout.Width(36f), GUILayout.Height(24f)))
            {
                GC.Collect();
                Resources.UnloadUnusedAssets();
                ShowToast("Triggered GC.Collect()");
            }
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_toastText))
            {
                GUILayout.Label($"<color=#4ADE80><b>{_toastText}</b></color>", _labelStyle);
            }

            // 6. Optional Top-Object Leak Scan breakdown
            if (_showLeakScan)
            {
                GUILayout.Space(4f);
                GUILayout.BeginHorizontal();
                GUILayout.Label("<color=#FB7185><b>TOP GAMEOBJECTS</b></color>", _labelStyle, GUILayout.Width(195f));
                GUILayout.Label("<color=#FB7185><b>TOP ACTIVE SCRIPTS</b></color>", _labelStyle);
                GUILayout.EndHorizontal();

                int rows = Mathf.Max(_topObjectLines.Count, _topComponentLines.Count);
                for (int i = 0; i < rows; i++)
                {
                    GUILayout.BeginHorizontal();
                    string left = i < _topObjectLines.Count ? _topObjectLines[i] : "";
                    string right = i < _topComponentLines.Count ? _topComponentLines[i] : "";
                    GUILayout.Label(left, _monoStyle, GUILayout.Width(195f));
                    GUILayout.Label(right, _monoStyle);
                    GUILayout.EndHorizontal();
                }
            }

            GUI.DragWindow(new Rect(0f, 0f, _windowRect.width, 26f));
        }

        private static string GetFpsColorHex(float fps)
        {
            if (fps >= 55f) return "#4ADE80";
            if (fps >= 30f) return "#FACC15";
            return "#F87171";
        }

        private static string FormatDeltaRich(int delta)
        {
            if (delta == 0) return "";
            if (delta > 0)
            {
                string col = delta >= 20 ? "#F87171" : "#FACC15";
                return $" <color={col}>(+{delta})</color>";
            }
            return $" <color=#4ADE80>({delta})</color>";
        }

        private static string FormatDeltaPlain(int delta)
        {
            if (delta > 0) return $"+{delta}";
            return delta.ToString();
        }

        private static long GetRecorderLast(ProfilerRecorder recorder)
        {
            return recorder.Valid ? recorder.LastValue : 0;
        }

        private static double GetRecorderAverage(ProfilerRecorder recorder)
        {
            if (!recorder.Valid || recorder.Count == 0) return 0d;
            double sum = 0d;
            int count = recorder.Count;
            for (int i = 0; i < count; i++)
            {
                sum += recorder.GetSample(i).Value;
            }
            return sum / count;
        }

        private static float GetRecorderAverageMs(ProfilerRecorder recorder)
        {
            // Main Thread & Render Thread report nanoseconds
            return (float)(GetRecorderAverage(recorder) * 1e-6);
        }
    }
}
