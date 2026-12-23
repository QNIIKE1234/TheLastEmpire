using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastEmpire
{
    /// <summary>
    /// Unity Editor Window for fine-tuning Golden Hour sun angles,
    /// Volumetric God Ray Beams (Sun Shafts), and Atmospheric Fog in URP.
    /// </summary>
    public class AtmosphericLightingEditorWindow : EditorWindow
    {
        [MenuItem("Tools/The Last Empire/Atmospheric Lighting & God Rays", false, 26)]
        [MenuItem("The Last Empire/Atmospheric Lighting & God Rays", false, 26)]
        public static void ShowWindow()
        {
            var window = GetWindow<AtmosphericLightingEditorWindow>("Atmosphere & God Rays");
            window.minSize = new Vector2(400, 560);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);

            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter
            };
            EditorGUILayout.LabelField("CINEMATIC ATMOSPHERE & GOD RAYS", titleStyle);
            EditorGUILayout.Space(5);

            EditorGUILayout.HelpBox(
                "Controls for URP Cinematic Golden Hour Lighting:\n" +
                "- Directional Light: Low pitch (20-30 deg) for diagonal sunbeams\n" +
                "- Volumetric God Rays: Animated dust motes & soft depth intersection\n" +
                "- ExponentialSquared Fog: Warm golden atmospheric mist\n" +
                "- Post-Processing: ACES Tonemapping, Warm Bloom, and SSAO",
                MessageType.Info);

            EditorGUILayout.Space(10);

            AtmosphericLightingController controller = AtmosphericLightingController.Instance;
            if (controller == null)
            {
                controller = Object.FindFirstObjectByType<AtmosphericLightingController>();
            }

            if (controller == null)
            {
                EditorGUILayout.HelpBox("No AtmosphericLightingController found in the open scene.", MessageType.Warning);
                if (GUILayout.Button("Create Atmospheric Lighting Controller in Scene", GUILayout.Height(36)))
                {
                    GameObject go = new GameObject("AtmosphericLightingManager");
                    controller = go.AddComponent<AtmosphericLightingController>();
                    Undo.RegisterCreatedObjectUndo(go, "Create Atmospheric Lighting Manager");
                    EditorUtility.SetDirty(go);
                }
                return;
            }

            SerializedObject so = new SerializedObject(controller);
            so.Update();

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("GTA VICE CITY MOOD & TONE (1986 MIAMI)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("enableViceCityMood"));
            EditorGUILayout.PropertyField(so.FindProperty("viceCityMoodIntensity"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("TROPICAL SUN (DIRECTIONAL LIGHT)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("sunLight"));
            EditorGUILayout.PropertyField(so.FindProperty("sunPitchAngle"));
            EditorGUILayout.PropertyField(so.FindProperty("sunYawAngle"));
            EditorGUILayout.PropertyField(so.FindProperty("goldenSunColor"));
            EditorGUILayout.PropertyField(so.FindProperty("sunIntensity"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("BANGKOK PM 2.5 SMOG & ATMOSPHERIC FOG", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("enableFog"));
            EditorGUILayout.PropertyField(so.FindProperty("goldenFogColor"));
            EditorGUILayout.PropertyField(so.FindProperty("duskFogColor"));
            EditorGUILayout.PropertyField(so.FindProperty("nightFogColor"));
            EditorGUILayout.PropertyField(so.FindProperty("fogStartDistance"));
            EditorGUILayout.PropertyField(so.FindProperty("fogEndDistance"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("AIRBORNE MICRO-DUST PARTICLES", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(so.FindProperty("enableDustMotes"));
            EditorGUILayout.PropertyField(so.FindProperty("dustMoteCount"));
            EditorGUILayout.PropertyField(so.FindProperty("dustMoteSize"));
            EditorGUILayout.PropertyField(so.FindProperty("dayDustColor"));
            EditorGUILayout.PropertyField(so.FindProperty("duskDustColor"));
            EditorGUILayout.PropertyField(so.FindProperty("nightDustColor"));
            EditorGUILayout.PropertyField(so.FindProperty("dustMoteMaterial"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            so.ApplyModifiedProperties();

            GUI.backgroundColor = new Color(1.0f, 0.38f, 0.76f);
            if (GUILayout.Button("Apply GTA Vice City (1986 Miami) Mood", GUILayout.Height(36)))
            {
                controller.ApplyViceCityAtmospherePalette();
                controller.ApplyAtmosphere();
                controller.DestroyLegacyGodRayContainers();
                controller.SetupGroundMist();
                controller.SetupDustMotes();
                controller.UpdateViceCityPostProcessingAndShaders(immediate: true);
                if (DayNightManager.Instance != null)
                {
                    DayNightManager.Instance.ApplyViceCityLightingPalette();
                    EditorUtility.SetDirty(DayNightManager.Instance);
                }
                EditorUtility.SetDirty(controller);
            }
            GUI.backgroundColor = Color.white;
        }
    }
}
