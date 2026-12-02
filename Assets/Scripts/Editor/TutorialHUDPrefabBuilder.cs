#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastEmpire.EditorTools
{
    public static class TutorialHUDPrefabBuilder
    {
        private const string PrefabPath = "Assets/Resources_Addressable/Prefabs/UI/Tutorial_HUD.prefab";

        [MenuItem("Tools/The Last Empire/UI/Place Tutorial_HUD in Current Scene")]
        public static void PlaceInCurrentScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[TutorialHUDPrefabBuilder] Could not find prefab at {PrefabPath}");
                return;
            }

            // If already present in scene, select it instead of duplicating
            TutorialHUD existing = Object.FindFirstObjectByType<TutorialHUD>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing.gameObject);
                Debug.Log("[TutorialHUDPrefabBuilder] Tutorial_HUD is already placed in this scene — selected it.");
                return;
            }

            Canvas targetCanvas = null;
            GameObject gameCanvasObj = GameObject.Find("GameUI_Canvas");
            if (gameCanvasObj != null) targetCanvas = gameCanvasObj.GetComponent<Canvas>();
            if (targetCanvas == null) targetCanvas = Object.FindFirstObjectByType<Canvas>();

            if (targetCanvas == null)
            {
                Debug.LogError("[TutorialHUDPrefabBuilder] No Canvas found in the active scene! Open Gameplay_3D first.");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, targetCanvas.transform);
            instance.name = "Tutorial_HUD";
            Undo.RegisterCreatedObjectUndo(instance, "Place Tutorial_HUD");
            EditorSceneManager.MarkSceneDirty(instance.scene);

            Selection.activeGameObject = instance;
            EditorGUIUtility.PingObject(instance);
            Debug.Log($"[TutorialHUDPrefabBuilder] Placed Tutorial_HUD under '{targetCanvas.name}'. Customize and save scene!");
        }
    }
}
#endif
