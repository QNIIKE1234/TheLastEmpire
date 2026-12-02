#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire.EditorTools
{
    /// <summary>
    /// Automatically builds ready-to-use Unity Prefabs for the 3D World Markers
    /// (Marker_Arrow_White, Marker_Exclamation_Red, Marker_Question_Gold) once Unity imports the OBJ meshes.
    /// </summary>
    [InitializeOnLoad]
    public static class WorldMarkerPrefabBuilder
    {
        private const string ModelsDir = "Assets/GeneratedModels/Markers";
        private const string MaterialsDir = "Assets/GeneratedModels/Markers/Materials";
        private const string PrefabsDir = "Assets/Resources_Addressable/Prefabs/VFX";

        private struct MarkerSpec
        {
            public string name;
            public string matName;
            public Vector3 defaultScale;
        }

        private static readonly MarkerSpec[] Specs = new[]
        {
            new MarkerSpec { name = "Marker_Arrow_White",       matName = "Mat_Marker_Arrow_White",       defaultScale = new Vector3(0.95f, 0.95f, 0.95f) },
            new MarkerSpec { name = "Marker_Exclamation_Red",   matName = "Mat_Marker_Exclamation_Red",   defaultScale = new Vector3(0.95f, 0.95f, 0.95f) },
            new MarkerSpec { name = "Marker_Question_Gold",     matName = "Mat_Marker_Question_Gold",     defaultScale = new Vector3(0.95f, 0.95f, 0.95f) }
        };

        static WorldMarkerPrefabBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfMissing;
        }

        private static void AutoBuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            bool anyMissing = false;
            for (int i = 0; i < Specs.Length; i++)
            {
                string prefabPath = $"{PrefabsDir}/{Specs[i].name}.prefab";
                string objPath = $"{ModelsDir}/{Specs[i].name}.obj";
                if (File.Exists(objPath) && AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
                {
                    anyMissing = true;
                    break;
                }
            }

            if (anyMissing)
            {
                BuildAllMarkerPrefabs();
            }
        }

        [MenuItem("Tools/The Last Empire/Markers/Rebuild World Marker Prefabs (Arrow, !, ?)")]
        public static void BuildAllMarkerPrefabs()
        {
            if (!Directory.Exists(PrefabsDir))
            {
                Directory.CreateDirectory(PrefabsDir);
            }

            int builtCount = 0;
            for (int i = 0; i < Specs.Length; i++)
            {
                MarkerSpec spec = Specs[i];
                string objPath = $"{ModelsDir}/{spec.name}.obj";
                string matPath = $"{MaterialsDir}/{spec.matName}.mat";
                string prefabPath = $"{PrefabsDir}/{spec.name}.prefab";

                // Ensure OBJ imports with smooth normals for crisp bevel highlights
                ModelImporter importer = AssetImporter.GetAtPath(objPath) as ModelImporter;
                if (importer != null)
                {
                    bool changed = false;
                    if (importer.importNormals != ModelImporterNormals.Calculate)
                    {
                        importer.importNormals = ModelImporterNormals.Calculate;
                        changed = true;
                    }
                    if (Mathf.Abs(importer.normalSmoothingAngle - 35f) > 0.5f)
                    {
                        importer.normalSmoothingAngle = 35f;
                        changed = true;
                    }
                    if (changed) importer.SaveAndReimport();
                }

                Mesh mesh = FindFirstMeshInAsset(objPath);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mesh == null)
                {
                    Debug.LogWarning($"[WorldMarkerPrefabBuilder] Mesh not yet imported at {objPath}. Re-run menu after Unity finishes importing.");
                    continue;
                }

                GameObject root = new GameObject(spec.name);
                GameObject visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = spec.defaultScale;

                MeshFilter mf = visual.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                MeshRenderer mr = visual.AddComponent<MeshRenderer>();
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                visual.AddComponent<WorldMarkerAnimator>();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
                builtCount++;
            }

            if (builtCount > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[WorldMarkerPrefabBuilder] Built {builtCount}/3 marker prefabs in {PrefabsDir}");
            }
        }

        private static Mesh FindFirstMeshInAsset(string assetPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (subAssets == null) return null;
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Mesh m) return m;
            }
            return null;
        }
    }
}
#endif
