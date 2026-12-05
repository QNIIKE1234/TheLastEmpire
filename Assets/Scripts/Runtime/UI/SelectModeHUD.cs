using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheLastEmpire
{
    /// <summary>
    /// Controls the Main Menu SelectMode_HUD modal (Tutorial / Survival / Story).
    /// Works out-of-the-box with zero manual Inspector wiring by auto-discovering the 3 mode cards
    /// inside ModePanel (left -> Tutorial, center -> Survival, right -> Story), adding Button + hover
    /// pop if needed, fixing duplicated "TUTORIAL" placeholder labels, and allowing ESC / backdrop click to close.
    /// Does not overwrite authored sprites, colors, or custom non-placeholder labels.
    /// </summary>
    public class SelectModeHUD : MonoBehaviour
    {
        [Header("Mode Buttons (Optional - Auto-Detected from ModePanel if empty)")]
        [Tooltip("ปุ่มเข้าโหมด Tutorial (บังคับตัวละคร Vanguard + แมพฝึกสอน 3x3 ทันที)")]
        [SerializeField] private Button tutorialBtn;
        [Tooltip("ปุ่มเข้าโหมด Survival (ไปหน้าเลือกตัวละคร CharacterSelectModal)")]
        [SerializeField] private Button survivalBtn;
        [Tooltip("ปุ่มเข้าโหมด Story (ตอนนี้แสดงแจ้งเตือน COMING SOON)")]
        [SerializeField] private Button storyBtn;
        [Tooltip("ปุ่มปิดหน้าต่างเลือกโหมด (ไม่ใส่ก็ได้ กด ESC หรือคลิกพื้นหลังมืดด้านนอกเพื่อปิดได้)")]
        [SerializeField] private Button closeBtn;

        [Header("Story Mode Coming Soon Popup")]
        [SerializeField] private string storyComingSoonTitle = "STORY MODE";
        [TextArea(2, 4)]
        [SerializeField] private string storyComingSoonMessage = "STORY MODE IS COMING SOON!\nSTAY TUNED FOR FUTURE UPDATES.";

        [Header("Interaction Options")]
        [SerializeField] private bool closeOnEscape = true;
        [SerializeField] private bool closeOnBackdropClick = true;
        [SerializeField] private bool attachHoverEffect = true;
        [SerializeField] private bool autoFixDuplicatedTutorialLabels = true;

        private bool _listenersWired = false;
        private bool _backdropWired = false;

        private void Awake()
        {
            AutoWireButtonsIfMissing();
            WireListeners();
            WireBackdropClickToClose();
        }

        private void Update()
        {
            if (!closeOnEscape || !gameObject.activeInHierarchy) return;

            // Do not close SelectMode_HUD while a Notification_HUD popup (e.g. Coming Soon) is active above it
            if (NotificationHUD.HasInstance && NotificationHUD.Instance.IsShowing) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        public void Open()
        {
            gameObject.SetActive(true);

            Transform panel = transform.Find("Panel");
            if (panel != null)
            {
                panel.gameObject.SetActive(true);
            }

            Transform modePanel = FindChildRecursiveIgnoreCase(transform, "ModePanel");
            if (modePanel != null)
            {
                modePanel.gameObject.SetActive(true);
            }

            // Ensure any CanvasGroup on root or Panel isn't left invisible/non-interactable
            CanvasGroup rootCg = GetComponent<CanvasGroup>();
            if (rootCg != null)
            {
                rootCg.alpha = 1f;
                rootCg.interactable = true;
                rootCg.blocksRaycasts = true;
            }
            if (panel != null)
            {
                CanvasGroup panelCg = panel.GetComponent<CanvasGroup>();
                if (panelCg != null)
                {
                    panelCg.alpha = 1f;
                    panelCg.interactable = true;
                    panelCg.blocksRaycasts = true;
                }
            }

            AutoWireButtonsIfMissing();
            WireListeners();
            WireBackdropClickToClose();

            transform.SetAsLastSibling();

            // Keep Notification_HUD above SelectMode_HUD when both live under MainMenuCanvas
            if (NotificationHUD.HasInstance && NotificationHUD.Instance.transform.parent == transform.parent)
            {
                NotificationHUD.Instance.transform.SetAsLastSibling();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            Transform panel = transform.Find("Panel");
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
            }
            gameObject.SetActive(false);
        }

        public void OnClickTutorial()
        {
            if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.StartTutorialMode();
            }
            else
            {
                TutorialManager.PrepareStartOrReplayTutorial();
                CharacterManager.SelectedCharacterId = TutorialManager.TutorialCharacterId;
                MainMenuManager.ShouldLoadSave = false;
                Close();
            }
        }

        public void OnClickSurvival()
        {
            if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.StartSurvivalCharacterSelect();
            }
            else
            {
                GameModeManager.SetMode(GameMode.Survival);
                TutorialManager.PendingAutoStartTutorial = false;
                Close();
            }
        }

        public void OnClickStory()
        {
            if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.OnClickStoryMode(storyComingSoonTitle, storyComingSoonMessage);
            }
            else
            {
                NotificationHUD.ShowInfo(storyComingSoonTitle, storyComingSoonMessage, okLabel: "OK");
            }
        }

        private void WireListeners()
        {
            if (_listenersWired) return;
            _listenersWired = true;

            WireButton(tutorialBtn, OnClickTutorial);
            WireButton(survivalBtn, OnClickSurvival);
            WireButton(storyBtn, OnClickStory);
            WireButton(closeBtn, Close);
        }

        private void WireButton(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveListener(action);
            btn.onClick.AddListener(action);

            if (attachHoverEffect && btn.GetComponent<MenuButtonHoverEffect>() == null)
            {
                btn.gameObject.AddComponent<MenuButtonHoverEffect>();
            }
        }

        private void WireBackdropClickToClose()
        {
            if (!closeOnBackdropClick || _backdropWired) return;
            _backdropWired = true;

            Transform backdrop = transform.Find("Panel");
            if (backdrop == null || backdrop.GetComponent<Image>() == null) return;

            SelectModeBackdropCloser closer = backdrop.GetComponent<SelectModeBackdropCloser>();
            if (closer == null)
            {
                closer = backdrop.gameObject.AddComponent<SelectModeBackdropCloser>();
            }
            closer.Initialize(this, backdrop.gameObject);
        }

        private void AutoWireButtonsIfMissing()
        {
            // 1. Name-based discovery for existing Button components
            if (tutorialBtn == null || survivalBtn == null || storyBtn == null || closeBtn == null)
            {
                Button[] buttons = GetComponentsInChildren<Button>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button btn = buttons[i];
                    if (btn == null) continue;
                    string n = btn.name.ToLowerInvariant();

                    if (tutorialBtn == null && n.Contains("tutorial"))
                    {
                        tutorialBtn = btn;
                    }
                    else if (survivalBtn == null && (n.Contains("survival") || n.Contains("surviver")))
                    {
                        survivalBtn = btn;
                    }
                    else if (storyBtn == null && n.Contains("story"))
                    {
                        storyBtn = btn;
                    }
                    else if (closeBtn == null && (n.Contains("close") || n.Contains("back") || n.Contains("cancel")))
                    {
                        closeBtn = btn;
                    }
                }
            }

            // 2. Positional fallback: find the 3 mode cards inside ModePanel (left=Tutorial, center=Survival, right=Story)
            if (tutorialBtn == null || survivalBtn == null || storyBtn == null)
            {
                List<Transform> cards = FindModeCardTransforms();
                if (cards.Count >= 3)
                {
                    if (tutorialBtn == null) tutorialBtn = EnsureClickableButton(cards[0]);
                    if (survivalBtn == null) survivalBtn = EnsureClickableButton(cards[1]);
                    if (storyBtn == null) storyBtn = EnsureClickableButton(cards[2]);
                }
            }

            // 3. Fix duplicated "TUTORIAL" placeholder labels on the Survival (middle) and Story (right) cards
            if (autoFixDuplicatedTutorialLabels)
            {
                FixPlaceholderLabelIfDuplicated(survivalBtn, "SURVIVAL");
                FixPlaceholderLabelIfDuplicated(storyBtn, "STORY");
            }
        }

        private List<Transform> FindModeCardTransforms()
        {
            Transform modePanel = FindChildRecursiveIgnoreCase(transform, "ModePanel")
                               ?? FindChildRecursiveIgnoreCase(transform, "Panel")
                               ?? transform;

            // BFS for the shallowest container holding at least 3 candidate card children
            Queue<Transform> queue = new Queue<Transform>();
            queue.Enqueue(modePanel);

            while (queue.Count > 0)
            {
                Transform current = queue.Dequeue();
                List<Transform> candidates = new List<Transform>();

                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (child == null || !child.gameObject.activeSelf) continue;

                    string lower = child.name.ToLowerInvariant();
                    if (lower.Contains("close") || lower.Contains("back") || lower.Contains("cancel"))
                    {
                        continue;
                    }

                    // A mode card has at least one Graphic (Image/TMP_Text) on itself or its children
                    if (child.GetComponentInChildren<Graphic>(true) != null)
                    {
                        candidates.Add(child);
                    }
                }

                if (candidates.Count == 3)
                {
                    SortCardsLeftToRight(current, candidates);
                    return candidates;
                }

                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (child != null && child.gameObject.activeSelf && child.childCount > 0)
                    {
                        queue.Enqueue(child);
                    }
                }
            }

            return new List<Transform>();
        }

        private static void SortCardsLeftToRight(Transform container, List<Transform> cards)
        {
            // HorizontalLayoutGroup lays out strictly by sibling index (anchoredPosition may not be calculated yet in Awake)
            if (container != null && container.GetComponent<HorizontalLayoutGroup>() != null)
            {
                cards.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
                return;
            }

            cards.Sort((a, b) =>
            {
                RectTransform ra = a as RectTransform;
                RectTransform rb = b as RectTransform;
                float xa = ra != null ? ra.anchoredPosition.x : a.localPosition.x;
                float xb = rb != null ? rb.anchoredPosition.x : b.localPosition.x;
                int cmp = xa.CompareTo(xb);
                return cmp != 0 ? cmp : a.GetSiblingIndex().CompareTo(b.GetSiblingIndex());
            });
        }

        private static Button EnsureClickableButton(Transform cardRoot)
        {
            if (cardRoot == null) return null;

            Button existing = cardRoot.GetComponent<Button>();
            if (existing != null) return existing;

            Button childBtn = cardRoot.GetComponentInChildren<Button>(true);
            if (childBtn != null) return childBtn;

            // Ensure there is a raycastable Graphic on cardRoot so clicks anywhere on the card register cleanly
            Graphic rootGraphic = cardRoot.GetComponent<Graphic>();
            if (rootGraphic == null)
            {
                Image hitImg = cardRoot.gameObject.AddComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0f);
                hitImg.raycastTarget = true;
                rootGraphic = hitImg;
            }
            else
            {
                rootGraphic.raycastTarget = true;
            }

            Button added = cardRoot.gameObject.AddComponent<Button>();
            added.targetGraphic = rootGraphic;
            // Preserve the user's authored card colors/sprites untouched (hover scale is provided by MenuButtonHoverEffect)
            added.transition = Selectable.Transition.None;
            return added;
        }

        private static void FixPlaceholderLabelIfDuplicated(Button modeBtn, string expectedLabel)
        {
            if (modeBtn == null || string.IsNullOrEmpty(expectedLabel)) return;

            TMP_Text[] labels = modeBtn.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                TMP_Text label = labels[i];
                if (label == null || string.IsNullOrWhiteSpace(label.text)) continue;

                string trimmed = label.text.Trim();
                if (trimmed.Equals("TUTORIAL", StringComparison.OrdinalIgnoreCase))
                {
                    label.text = expectedLabel;
                    return;
                }
            }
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

    /// <summary>
    /// Closes SelectModeHUD when the player clicks directly on the dark fullscreen backdrop outside ModePanel.
    /// </summary>
    public class SelectModeBackdropCloser : MonoBehaviour, IPointerClickHandler
    {
        private SelectModeHUD _owner;
        private GameObject _backdropObj;

        public void Initialize(SelectModeHUD owner, GameObject backdropObj)
        {
            _owner = owner;
            _backdropObj = backdropObj;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_owner == null || eventData == null) return;
            if (NotificationHUD.HasInstance && NotificationHUD.Instance.IsShowing) return;

            if (eventData.pointerCurrentRaycast.gameObject == _backdropObj)
            {
                _owner.Close();
            }
        }
    }
}
