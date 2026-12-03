using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using TheLastEmpire.Story;
using UnityEngine.InputSystem;

namespace TheLastEmpire.UI
{
    public class DialogueUI : MonoBehaviour, IPopUp
    {
        public static bool HasInstance => _instance != null;

        public static DialogueUI Instance
        {
            get
            {
                if (_instance == null || _instance._isProceduralUI)
                {
                    DialogueUI sceneUi = FindPreferredSceneDialogueUI();
                    if (sceneUi != null)
                    {
                        if (_instance != null && _instance != sceneUi && _instance._isProceduralUI)
                        {
                            Destroy(_instance.gameObject);
                        }
                        _instance = sceneUi;
                        return _instance;
                    }
                }

                if (_instance == null)
                {
                    GameObject go = new GameObject("DialogueUIManager");
                    _instance = go.AddComponent<DialogueUI>();
                }
                return _instance;
            }
        }
        private static DialogueUI _instance;

        private static DialogueUI FindPreferredSceneDialogueUI()
        {
            DialogueUI[] all = Object.FindObjectsByType<DialogueUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            DialogueUI fallback = null;
            for (int i = 0; i < all.Length; i++)
            {
                DialogueUI candidate = all[i];
                if (candidate == null) continue;
                if (candidate.dialogueContainer != null && !candidate._isProceduralUI)
                {
                    return candidate;
                }
                if (fallback == null) fallback = candidate;
            }
            return fallback;
        }

        [Header("UI Customization")]
        [SerializeField] private Color panelColor = new Color(0.08f, 0.08f, 0.1f, 0.95f);
        [SerializeField] private Color accentColor = new Color(0.95f, 0.75f, 0.2f, 1f);

        [Header("UI References (Optional Override)")]
        [SerializeField] private GameObject dialogueContainer;
        [SerializeField] private TMP_Text speakerNameText;
        [SerializeField] private TMP_Text dialogueBodyText;
        [SerializeField] private GameObject portraitBox;
        [SerializeField] private Image portraitImage;
        [SerializeField] private GameObject hintPanel;
        [SerializeField] private Button talkChoiceButton;
        [SerializeField] private Button shopChoiceButton;

        [Header("Settings")]
        [SerializeField] private float typingSpeed = 0.03f;

        private DialogueTreeSO _currentDialogueTree;
        private readonly List<DialogueNode> _activeLines = new List<DialogueNode>();
        private Sprite _fallbackPortrait;
        private int _currentLineIndex = 0;
        private bool _isTyping = false;
        private string _currentFullText = "";
        private Coroutine _typewriterCoroutine;

        // NPC Interaction Hub State ([E] opens panel -> [E] Shop or [Q] Talk)
        private NPCController _activeHubNpc;
        private bool _isHubChoiceMode = false;
        private int _openedFrame = -1;
        private int _modeChangedFrame = -1;
        private bool _hubButtonsWired = false;

        private RectTransform _bodyTextRect;
        private bool _isProceduralUI = false;
        private bool _savedCursorVisible = true;
        private CursorLockMode _savedCursorLockState = CursorLockMode.None;

        public bool IsDialogueActive => dialogueContainer != null && dialogueContainer.activeSelf;
        public bool IsHubChoiceMode => IsDialogueActive && _isHubChoiceMode;

        private void Awake()
        {
            // If an old procedural fallback instance existed from another scene, replace it with the real scene Dialog_HUD!
            if (_instance != null && _instance != this && _instance._isProceduralUI && dialogueContainer != null)
            {
                Destroy(_instance.gameObject);
                _instance = null;
            }

            if (_instance == null)
            {
                _instance = this;

                if (dialogueContainer == null)
                {
                    CreateProceduralUI();
                }
                else
                {
                    if (transform.parent == null)
                    {
                        DontDestroyOnLoad(gameObject);
                    }
                    ResolveHubReferences();
                    dialogueContainer.SetActive(false);
                    if (dialogueBodyText != null)
                    {
                        _bodyTextRect = dialogueBodyText.GetComponent<RectTransform>();
                    }
                }
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void ResolveHubReferences()
        {
            if (dialogueContainer == null) return;

            if (hintPanel == null)
            {
                Transform hintTr = FindDescendantIgnoreCase(dialogueContainer.transform, "Hint_Panel");
                if (hintTr != null) hintPanel = hintTr.gameObject;
            }

            Transform buttonSearchRoot = hintPanel != null ? hintPanel.transform : dialogueContainer.transform;

            if (talkChoiceButton == null)
            {
                Transform qTr = FindDescendantIgnoreCase(buttonSearchRoot, "Q_Button");
                if (qTr != null) talkChoiceButton = qTr.GetComponent<Button>();
            }

            if (shopChoiceButton == null)
            {
                Transform eTr = FindDescendantIgnoreCase(buttonSearchRoot, "E_Button");
                if (eTr != null) shopChoiceButton = eTr.GetComponent<Button>();
            }

            if (portraitImage == null)
            {
                Transform pTr = FindDescendantIgnoreCase(dialogueContainer.transform, "Profiole")
                             ?? FindDescendantIgnoreCase(dialogueContainer.transform, "Profile")
                             ?? FindDescendantIgnoreCase(dialogueContainer.transform, "PortraitImage");
                if (pTr != null) portraitImage = pTr.GetComponent<Image>();
            }

            if (!_hubButtonsWired)
            {
                if (talkChoiceButton != null)
                {
                    talkChoiceButton.onClick.AddListener(SelectHubTalk);
                }
                if (shopChoiceButton != null)
                {
                    shopChoiceButton.onClick.AddListener(SelectHubShop);
                }
                _hubButtonsWired = (talkChoiceButton != null || shopChoiceButton != null);
            }
        }

        private static Transform FindDescendantIgnoreCase(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
                Transform nested = FindDescendantIgnoreCase(child, targetName);
                if (nested != null) return nested;
            }
            return null;
        }

        private void Update()
        {
            if (!IsDialogueActive) return;

            // Co-op / Online Safety: Auto-close if local player is downed or active NPC disappeared / moved out of range (e.g. stage warp)
            PlayerController localPlayer = TheLastEmpire.Network.PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (localPlayer != null && !localPlayer.IsRemotePlayer && localPlayer.IsDowned)
            {
                EndDialogue();
                return;
            }
            if (_activeHubNpc != null)
            {
                if (!_activeHubNpc.gameObject.activeInHierarchy || !_activeHubNpc.CanInteract)
                {
                    EndDialogue();
                    return;
                }
                if (localPlayer != null && !localPlayer.IsRemotePlayer &&
                    Vector3.Distance(localPlayer.transform.position, _activeHubNpc.transform.position) > _activeHubNpc.InteractRange + 3.0f)
                {
                    EndDialogue();
                    return;
                }
            }

            // Prevent same-frame double-trigger from the [E] press that opened this panel
            if (Time.frameCount <= _openedFrame || Time.frameCount <= _modeChangedFrame) return;

            if (_isHubChoiceMode)
            {
                if (Keyboard.current != null)
                {
                    if (Keyboard.current.eKey.wasPressedThisFrame && _activeHubNpc != null && _activeHubNpc.HasShop)
                    {
                        SelectHubShop();
                        return;
                    }
                    if (Keyboard.current.qKey.wasPressedThisFrame)
                    {
                        SelectHubTalk();
                        return;
                    }
                    if (Keyboard.current.spaceKey.wasPressedThisFrame && _isTyping)
                    {
                        FinishCurrentTyping();
                        return;
                    }
                }
                return;
            }

            // Dialogue Reading Mode: Space, Enter, or Left Click advances dialogue
            bool pressedAdvanceKey = Keyboard.current != null &&
                                     (Keyboard.current.spaceKey.wasPressedThisFrame ||
                                      Keyboard.current.enterKey.wasPressedThisFrame ||
                                      Keyboard.current.numpadEnterKey.wasPressedThisFrame);
            bool clickedAdvance = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

            if (pressedAdvanceKey || clickedAdvance)
            {
                AdvanceDialogue();
            }
        }

        /// <summary>
        /// Opens the NPC Interaction Hub Panel (Dialog_HUD/Panel) when pressing [E] near an NPC.
        /// Inside this panel, the player can press [E] (or click E_Button) to open Shop, or [Q] (or click Q_Button) to Talk.
        /// </summary>
        public void OpenNpcInteractionHub(NPCController npc)
        {
            if (npc == null) return;

            if (dialogueContainer == null)
            {
                CreateProceduralUI();
            }
            ResolveHubReferences();

            bool wasAlreadyOpen = IsDialogueActive;
            _activeHubNpc = npc;
            _isHubChoiceMode = true;
            _currentDialogueTree = null;
            _activeLines.Clear();
            _currentLineIndex = 0;
            _fallbackPortrait = npc.DisplayPortraitSprite;
            _openedFrame = Time.frameCount;
            _modeChangedFrame = Time.frameCount;

            if (dialogueContainer != null)
                dialogueContainer.SetActive(true);

            if (hintPanel != null)
                hintPanel.SetActive(true);

            if (talkChoiceButton != null)
                talkChoiceButton.gameObject.SetActive(true);

            if (shopChoiceButton != null)
                shopChoiceButton.gameObject.SetActive(npc.HasShop);

            if (speakerNameText != null)
            {
                speakerNameText.text = string.IsNullOrWhiteSpace(npc.NpcName) ? "NPC" : npc.NpcName;
            }

            ApplyPortrait(_fallbackPortrait);

            if (!wasAlreadyOpen)
            {
                EnterPopupState();
            }

            string greeting = npc.GetHubGreetingLine();
            StartTypingText(greeting);
        }

        public void SelectHubShop()
        {
            if (!IsDialogueActive || !_isHubChoiceMode) return;
            NPCController npc = _activeHubNpc;
            if (npc == null || !npc.HasShop) return;

            EndDialogue();
            npc.OpenShop();
        }

        public void SelectHubTalk()
        {
            if (!IsDialogueActive || !_isHubChoiceMode) return;
            NPCController npc = _activeHubNpc;
            if (npc == null)
            {
                EndDialogue();
                return;
            }

            _isHubChoiceMode = false;
            _modeChangedFrame = Time.frameCount;

            if (hintPanel != null)
                hintPanel.SetActive(false);

            DialogueTreeSO tree = npc.GetEffectiveDialogueTree();
            _fallbackPortrait = npc.DisplayPortraitSprite;
            _currentLineIndex = 0;
            _activeLines.Clear();

            if (tree != null && tree.dialogueLines != null && tree.dialogueLines.Count > 0)
            {
                _currentDialogueTree = tree;
                _activeLines.AddRange(tree.dialogueLines);
            }
            else
            {
                _currentDialogueTree = null;
                _activeLines.Add(new DialogueNode
                {
                    speakerName = string.IsNullOrWhiteSpace(npc.NpcName) ? "NPC" : npc.NpcName,
                    dialogueText = npc.GetTalkFallbackLine(),
                    speakerPortrait = _fallbackPortrait
                });
            }

            PlayNextLine();
        }

        public void StartDialogue(string dialogueId, Sprite fallbackPortrait = null)
        {
            if (DialogueDatabase.Instance != null)
            {
                DialogueTreeSO tree = DialogueDatabase.Instance.GetDialogueTree(dialogueId);
                if (tree != null)
                {
                    StartDialogue(tree, fallbackPortrait);
                    return;
                }
            }
            Debug.LogWarning($"[DialogueUI] Cannot find dialogue with ID '{dialogueId}' in DialogueDatabase.");
        }

        public void StartDialogue(DialogueTreeSO dialogueTree, Sprite fallbackPortrait = null)
        {
            if (dialogueTree == null || dialogueTree.dialogueLines == null || dialogueTree.dialogueLines.Count == 0) return;

            if (dialogueContainer == null)
            {
                CreateProceduralUI();
            }
            ResolveHubReferences();

            bool wasAlreadyOpen = IsDialogueActive;
            _activeHubNpc = null;
            _isHubChoiceMode = false;
            _currentDialogueTree = dialogueTree;
            _activeLines.Clear();
            _activeLines.AddRange(dialogueTree.dialogueLines);
            _fallbackPortrait = fallbackPortrait;
            _currentLineIndex = 0;
            _openedFrame = Time.frameCount;
            _modeChangedFrame = Time.frameCount;

            if (dialogueContainer != null)
                dialogueContainer.SetActive(true);

            if (hintPanel != null)
                hintPanel.SetActive(false);

            if (!wasAlreadyOpen)
            {
                EnterPopupState();
            }

            PlayNextLine();
        }

        private void EnterPopupState()
        {
            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Push(this);
            }

            _savedCursorVisible = Cursor.visible;
            _savedCursorLockState = Cursor.lockState;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            // Do not freeze Time.timeScale during NPC conversations (both Solo and Multiplayer keep world time running)
        }

        private void ApplyPortrait(Sprite portraitToUse)
        {
            GameObject boxToToggle = portraitBox != null ? portraitBox : (portraitImage != null ? portraitImage.gameObject : null);

            if (portraitImage != null && portraitToUse != null)
            {
                portraitImage.sprite = portraitToUse;
                portraitImage.preserveAspect = true;
                portraitImage.color = Color.white;
                if (boxToToggle != null) boxToToggle.SetActive(true);

                // แก้ไข: ปรับ offsetMin เฉพาะกรณี Procedural UI เท่านั้น เพื่อไม่ให้เขียนทับค่า Left/Right ที่จัดไว้ใน Inspector
                if (_bodyTextRect != null && _isProceduralUI)
                {
                    _bodyTextRect.offsetMin = new Vector2(195f, 30f);
                }
            }
            else
            {
                if (boxToToggle != null) boxToToggle.SetActive(false);

                if (_bodyTextRect != null && _isProceduralUI)
                {
                    _bodyTextRect.offsetMin = new Vector2(35f, 30f);
                }
            }
        }

        private void StartTypingText(string fullText)
        {
            _currentFullText = fullText ?? "";
            if (_typewriterCoroutine != null)
            {
                StopCoroutine(_typewriterCoroutine);
            }
            _typewriterCoroutine = StartCoroutine(TypewriterEffect(_currentFullText));
        }

        private void FinishCurrentTyping()
        {
            if (_typewriterCoroutine != null)
            {
                StopCoroutine(_typewriterCoroutine);
                _typewriterCoroutine = null;
            }
            if (dialogueBodyText != null)
            {
                dialogueBodyText.text = _currentFullText;
            }
            _isTyping = false;
        }

        private static bool IsGenericSpeakerName(string speakerName)
        {
            if (string.IsNullOrWhiteSpace(speakerName)) return true;
            string clean = speakerName.Trim();
            return string.Equals(clean, "Merchant", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "NPC", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "Survivor", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "Shopkeeper", System.StringComparison.OrdinalIgnoreCase);
        }

        private void PlayNextLine()
        {
            if (dialogueBodyText == null) return;

            if (_currentLineIndex < _activeLines.Count)
            {
                DialogueNode node = _activeLines[_currentLineIndex];
                if (speakerNameText != null)
                {
                    string npcRealName = _activeHubNpc != null && !string.IsNullOrWhiteSpace(_activeHubNpc.NpcName)
                        ? _activeHubNpc.NpcName
                        : "NPC";

                    // If talking to a specific NPC and the dialogue line uses an empty or generic speaker name, keep the NPC's real name
                    bool useNpcRealName = string.IsNullOrWhiteSpace(node.speakerName) ||
                        (_activeHubNpc != null && IsGenericSpeakerName(node.speakerName));
                    speakerNameText.text = useNpcRealName ? npcRealName : node.speakerName;
                }

                // Handle Speaker Portrait: prefer line portrait only when explicitly set, otherwise keep the active NPC's portrait
                Sprite portraitToUse = node.speakerPortrait != null ? node.speakerPortrait : _fallbackPortrait;
                ApplyPortrait(portraitToUse);

                StartTypingText(node.dialogueText);
            }
            else
            {
                EndDialogue();
            }
        }

        private void AdvanceDialogue()
        {
            if (_isTyping)
            {
                FinishCurrentTyping();
            }
            else
            {
                // Trigger events from the finished line
                if (_currentLineIndex < _activeLines.Count)
                {
                    DialogueNode currentNode = _activeLines[_currentLineIndex];
                    currentNode.onDialogueEnd?.Invoke();
                }

                // Go to next line
                _currentLineIndex++;
                PlayNextLine();
            }
        }

        public void EndDialogue()
        {
            if (_typewriterCoroutine != null)
            {
                StopCoroutine(_typewriterCoroutine);
                _typewriterCoroutine = null;
            }
            _isTyping = false;
            _isHubChoiceMode = false;
            _activeHubNpc = null;

            if (dialogueContainer != null)
                dialogueContainer.SetActive(false);

            if (hintPanel != null)
                hintPanel.SetActive(false);

            _currentDialogueTree = null;
            _activeLines.Clear();
            _fallbackPortrait = null;
            _currentLineIndex = 0;

            if (PopUpManager.Instance != null)
            {
                PopUpManager.Instance.Remove(this);
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        public void ClosePopUp()
        {
            if (IsDialogueActive)
            {
                EndDialogue();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private IEnumerator TypewriterEffect(string text)
        {
            _isTyping = true;
            if (dialogueBodyText != null)
            {
                dialogueBodyText.text = "";
                foreach (char c in text.ToCharArray())
                {
                    dialogueBodyText.text += c;
                    // Use unscaledDeltaTime since timeScale is 0
                    yield return new WaitForSecondsRealtime(typingSpeed);
                }
            }
            _isTyping = false;
        }

        // =====================================================
        //  Procedural UI Fallback
        // =====================================================

        private void CreateProceduralUI()
        {
            if (dialogueContainer != null) return;
            _isProceduralUI = true;

            GameObject canvasObj = new GameObject("DialogueCanvas");
            DontDestroyOnLoad(canvasObj);
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            canvasObj.AddComponent<GraphicRaycaster>();

            // Dialogue Box Container
            dialogueContainer = new GameObject("DialoguePanel");
            dialogueContainer.transform.SetParent(canvasObj.transform, false);

            Image panelImage = dialogueContainer.AddComponent<Image>();
            panelImage.color = panelColor;

            RectTransform containerRect = dialogueContainer.GetComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0.2f, 0.05f);
            containerRect.anchorMax = new Vector2(0.8f, 0.28f);
            containerRect.offsetMin = Vector2.zero;
            containerRect.offsetMax = Vector2.zero;

            // Border
            GameObject borderObj = new GameObject("Border");
            borderObj.transform.SetParent(dialogueContainer.transform, false);
            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.4f);
            RectTransform borderRect = borderObj.GetComponent<RectTransform>();
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = new Vector2(-3f, -3f);
            borderRect.offsetMax = new Vector2(3f, 3f);
            borderObj.transform.SetAsFirstSibling();

            // Speaker Name Badge
            GameObject nameBadgeObj = new GameObject("NameBadge");
            nameBadgeObj.transform.SetParent(dialogueContainer.transform, false);
            Image nameBadgeBg = nameBadgeObj.AddComponent<Image>();
            nameBadgeBg.color = new Color(0.12f, 0.12f, 0.16f, 0.98f);

            RectTransform badgeRect = nameBadgeObj.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(0f, 1f);
            badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(25f, 0f);
            badgeRect.sizeDelta = new Vector2(200f, 40f);

            // Badge Border
            GameObject badgeBorder = new GameObject("BadgeBorder");
            badgeBorder.transform.SetParent(nameBadgeObj.transform, false);
            Image bbImg = badgeBorder.AddComponent<Image>();
            bbImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.7f);
            RectTransform bbRect = badgeBorder.GetComponent<RectTransform>();
            bbRect.anchorMin = Vector2.zero;
            bbRect.anchorMax = Vector2.one;
            bbRect.offsetMin = new Vector2(-2f, -2f);
            bbRect.offsetMax = new Vector2(2f, 2f);
            badgeBorder.transform.SetAsFirstSibling();

            // Speaker Name Text
            GameObject nameTextObj = new GameObject("SpeakerNameText");
            nameTextObj.transform.SetParent(nameBadgeObj.transform, false);
            speakerNameText = nameTextObj.AddComponent<TextMeshProUGUI>();
            speakerNameText.text = "NPC";
            speakerNameText.fontSize = 24;
            speakerNameText.fontStyle = FontStyles.Bold;
            speakerNameText.color = accentColor;
            speakerNameText.alignment = TextAlignmentOptions.Center;
            RectTransform ntRect = nameTextObj.GetComponent<RectTransform>();
            ntRect.anchorMin = Vector2.zero;
            ntRect.anchorMax = Vector2.one;
            ntRect.offsetMin = Vector2.zero;
            ntRect.offsetMax = Vector2.zero;

            // Portrait Box Container
            portraitBox = new GameObject("PortraitBox");
            portraitBox.transform.SetParent(dialogueContainer.transform, false);
            Image pBoxBg = portraitBox.AddComponent<Image>();
            pBoxBg.color = new Color(0.12f, 0.12f, 0.16f, 0.98f);

            RectTransform pBoxRect = portraitBox.GetComponent<RectTransform>();
            pBoxRect.anchorMin = new Vector2(0f, 0.5f);
            pBoxRect.anchorMax = new Vector2(0f, 0.5f);
            pBoxRect.pivot = new Vector2(0f, 0.5f);
            pBoxRect.anchoredPosition = new Vector2(25f, -8f);
            pBoxRect.sizeDelta = new Vector2(150f, 150f);

            // Portrait Border
            GameObject pBorder = new GameObject("PortraitBorder");
            pBorder.transform.SetParent(portraitBox.transform, false);
            Image pbImg = pBorder.AddComponent<Image>();
            pbImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.6f);
            RectTransform pbRect = pBorder.GetComponent<RectTransform>();
            pbRect.anchorMin = Vector2.zero;
            pbRect.anchorMax = Vector2.one;
            pbRect.offsetMin = new Vector2(-2f, -2f);
            pbRect.offsetMax = new Vector2(2f, 2f);
            pBorder.transform.SetAsFirstSibling();

            // Portrait Image
            GameObject pImgObj = new GameObject("PortraitImage");
            pImgObj.transform.SetParent(portraitBox.transform, false);
            portraitImage = pImgObj.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            RectTransform piRect = pImgObj.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(4f, 4f);
            piRect.offsetMax = new Vector2(-4f, -4f);

            portraitBox.SetActive(false);

            // Dialogue Body Text
            GameObject bodyTextObj = new GameObject("DialogueBodyText");
            bodyTextObj.transform.SetParent(dialogueContainer.transform, false);
            dialogueBodyText = bodyTextObj.AddComponent<TextMeshProUGUI>();
            dialogueBodyText.text = "...";
            dialogueBodyText.fontSize = 26;
            dialogueBodyText.color = Color.white;
            dialogueBodyText.alignment = TextAlignmentOptions.TopLeft;
            dialogueBodyText.enableWordWrapping = true;
            dialogueBodyText.lineSpacing = 8f;

            _bodyTextRect = bodyTextObj.GetComponent<RectTransform>();
            _bodyTextRect.anchorMin = Vector2.zero;
            _bodyTextRect.anchorMax = Vector2.one;
            _bodyTextRect.offsetMin = new Vector2(35f, 30f);
            _bodyTextRect.offsetMax = new Vector2(-35f, -32f);

            // Continue Hint
            GameObject hintObj = new GameObject("ContinueHint");
            hintObj.transform.SetParent(dialogueContainer.transform, false);
            TMP_Text hintText = hintObj.AddComponent<TextMeshProUGUI>();
            hintText.text = "[ Space / Left Click ]";
            hintText.fontSize = 18;
            hintText.color = new Color(0.7f, 0.7f, 0.75f, 0.8f);
            hintText.alignment = TextAlignmentOptions.Right;

            RectTransform hintRect = hintObj.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.anchoredPosition = new Vector2(-25f, 12f);
            hintRect.sizeDelta = new Vector2(300f, 25f);

            dialogueContainer.SetActive(false);
        }
    }
}
