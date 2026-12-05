using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastEmpire.EditorTools
{
    /// <summary>
    /// Automatically attaches SelectModeHUD to MainMenuCanvas/SelectMode_HUD, ensures the 3 cards
    /// inside ModePanel have Button components, wires tutorialBtn/survivalBtn/storyBtn into
    /// SelectModeHUD, wires selectModeModalObj into MainMenuManager, and fixes duplicated
    /// "TUTORIAL" placeholder labels into SURVIVAL / STORY right in the open MainMenu scene.
    /// </summary>
    [InitializeOnLoad]
    public static class SelectModeHUDAutoWirer
    {
        static SelectModeHUDAutoWirer()
        {
            EditorApplication.delayCall += TryAutoWireActiveMainMenu;
        }

        [MenuItem("The Last Empire/Wire SelectMode_HUD in MainMenu")]
        public static void WireFromMenu()
        {
            WireActiveMainMenu(forceLog: true);
        }

        private static void TryAutoWireActiveMainMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            WireActiveMainMenu(forceLog: false);
        }

        private static void WireActiveMainMenu(bool forceLog)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded) return;
            if (!activeScene.name.Equals("MainMenu", StringComparison.OrdinalIgnoreCase)) return;

            MainMenuManager menuMgr = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include);
            GameObject selectModeObj = FindGameObjectInScene(activeScene, "SelectMode_HUD");
            if (selectModeObj == null)
            {
                if (forceLog) Debug.LogWarning("[SelectModeHUDAutoWirer] SelectMode_HUD not found in MainMenu.");
                return;
            }

            bool changed = false;

            // 1. Attach SelectModeHUD component if missing
            SelectModeHUD hud = selectModeObj.GetComponent<SelectModeHUD>();
            if (hud == null)
            {
                hud = Undo.AddComponent<SelectModeHUD>(selectModeObj);
                changed = true;
            }

            // 2. Discover the 3 mode cards inside ModePanel
            Transform modePanel = FindChildRecursiveIgnoreCase(selectModeObj.transform, "ModePanel");
            List<Transform> cards = CollectThreeCards(modePanel);

            SerializedObject hudSo = new SerializedObject(hud);
            SerializedProperty tutProp = hudSo.FindProperty("tutorialBtn");
            SerializedProperty survProp = hudSo.FindProperty("survivalBtn");
            SerializedProperty storyProp = hudSo.FindProperty("storyBtn");

            if (cards.Count >= 3)
            {
                Button b0 = EnsureButton(cards[0], ref changed);
                Button b1 = EnsureButton(cards[1], ref changed);
                Button b2 = EnsureButton(cards[2], ref changed);

                if (tutProp != null && tutProp.objectReferenceValue != b0)
                {
                    tutProp.objectReferenceValue = b0;
                    changed = true;
                }
                if (survProp != null && survProp.objectReferenceValue != b1)
                {
                    survProp.objectReferenceValue = b1;
                    changed = true;
                }
                if (storyProp != null && storyProp.objectReferenceValue != b2)
                {
                    storyProp.objectReferenceValue = b2;
                    changed = true;
                }

                // Fix duplicated "TUTORIAL" labels on Card 1 & Card 2 in Edit Mode too
                if (FixDuplicatedLabel(cards[1], "SURVIVAL")) changed = true;
                if (FixDuplicatedLabel(cards[2], "STORY")) changed = true;
            }

            if (changed)
            {
                hudSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hud);
            }

            // 3. Wire MainMenuManager.selectModeModalObj if empty
            if (menuMgr != null)
            {
                SerializedObject mgrSo = new SerializedObject(menuMgr);
                SerializedProperty modalProp = mgrSo.FindProperty("selectModeModalObj");
                if (modalProp != null && modalProp.objectReferenceValue != selectModeObj)
                {
                    modalProp.objectReferenceValue = selectModeObj;
                    mgrSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(menuMgr);
                    changed = true;
                }
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                Debug.Log("[SelectModeHUDAutoWirer] Attached & wired SelectModeHUD + 3 mode buttons + MainMenuManager.selectModeModalObj in MainMenu!");
            }
            else if (forceLog)
            {
                Debug.Log("[SelectModeHUDAutoWirer] SelectMode_HUD is already wired.");
            }
        }

        private static List<Transform> CollectThreeCards(Transform modePanel)
        {
            List<Transform> list = new List<Transform>();
            if (modePanel == null) return list;

            for (int i = 0; i < modePanel.childCount; i++)
            {
                Transform c = modePanel.GetChild(i);
                if (c != null && c.gameObject.activeSelf && c.GetComponentInChildren<Graphic>(true) != null)
                {
                    list.Add(c);
                }
            }

            if (list.Count == 3)
            {
                if (modePanel.GetComponent<HorizontalLayoutGroup>() != null)
                {
                    list.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
                }
                else
                {
                    list.Sort((a, b) =>
                    {
                        RectTransform ra = a as RectTransform;
                        RectTransform rb = b as RectTransform;
                        float xa = ra != null ? ra.anchoredPosition.x : a.localPosition.x;
                        float xb = rb != null ? rb.anchoredPosition.x : b.localPosition.x;
                        return xa.CompareTo(xb);
                    });
                }
            }

            return list;
        }

        private static Button EnsureButton(Transform card, ref bool changed)
        {
            if (card == null) return null;

            Button btn = card.GetComponent<Button>();
            if (btn != null) return btn;

            Button childBtn = card.GetComponentInChildren<Button>(true);
            if (childBtn != null) return childBtn;

            Graphic g = card.GetComponent<Graphic>();
            if (g == null)
            {
                Image img = Undo.AddComponent<Image>(card.gameObject);
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = true;
                g = img;
            }
            else if (!g.raycastTarget)
            {
                g.raycastTarget = true;
                EditorUtility.SetDirty(g);
            }

            btn = Undo.AddComponent<Button>(card.gameObject);
            btn.targetGraphic = g;
            btn.transition = Selectable.Transition.None;
            EditorUtility.SetDirty(btn);
            changed = true;
            return btn;
        }

        private static bool FixDuplicatedLabel(Transform card, string expectedLabel)
        {
            if (card == null) return false;
            TMP_Text[] texts = card.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null || string.IsNullOrWhiteSpace(t.text)) continue;
                if (t.text.Trim().Equals("TUTORIAL", StringComparison.OrdinalIgnoreCase))
                {
                    t.text = expectedLabel;
                    EditorUtility.SetDirty(t);
                    return true;
                }
            }
            return false;
        }

        private static GameObject FindGameObjectInScene(Scene scene, string targetName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return roots[i];
                }
                Transform found = FindChildRecursiveIgnoreCase(roots[i].transform, targetName);
                if (found != null) return found.gameObject;
            }
            return null;
        }

        private static Transform FindChildRecursiveIgnoreCase(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
                Transform found = FindChildRecursiveIgnoreCase(child, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
