using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace TheLastEmpire
{
    /// <summary>
    /// Component สำหรับ Quick Slot 1 ช่องใน QuickSlot_HUD (ช่อง 1 - 5)
    /// รองรับทั้งการคลิกใช้/เคลียร์ของ และรับ Drag & Drop จาก Inventory
    /// </summary>
    public class QuickSlotUIItem : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        [SerializeField] private int slotIndex;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text keyText;
        [SerializeField] private TMP_Text quantityText;
        [SerializeField] private Image frameImage;

        private GameObject _quantityRoot;

        public int SlotIndex => slotIndex;

        public void Setup(int index)
        {
            slotIndex = index;
            ResolveReferences();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        public void ResolveReferences()
        {
            if (iconImage == null)
            {
                Transform iconT = transform.Find("Icon");
                if (iconT != null) iconImage = iconT.GetComponent<Image>();
            }

            if (keyText == null)
            {
                Transform textT = transform.Find("Text")
                               ?? transform.Find("Image/Text (TMP)")
                               ?? transform.Find("Image/Text")
                               ?? transform.Find("KeyBadge/Text (TMP)");
                if (textT != null) keyText = textT.GetComponent<TMP_Text>();
            }

            if (frameImage == null)
            {
                frameImage = GetComponent<Image>();
            }

            if (quantityText == null)
            {
                Transform countT = transform.Find("Amount")
                                ?? transform.Find("AmountText")
                                ?? transform.Find("Amount_Text")
                                ?? transform.Find("CountText")
                                ?? transform.Find("Count");
                if (countT != null)
                {
                    quantityText = countT.GetComponent<TMP_Text>() ?? countT.GetComponentInChildren<TMP_Text>(true);
                    _quantityRoot = countT.gameObject;
                }
                else
                {
                    // Fallback: detect any other TMP_Text child that is not keyText
                    TMP_Text[] allTexts = GetComponentsInChildren<TMP_Text>(true);
                    for (int i = 0; i < allTexts.Length; i++)
                    {
                        if (allTexts[i] != null && allTexts[i] != keyText)
                        {
                            quantityText = allTexts[i];
                            _quantityRoot = (quantityText.transform.parent != null && quantityText.transform.parent != transform)
                                ? quantityText.transform.parent.gameObject
                                : quantityText.gameObject;
                            break;
                        }
                    }
                }

                if (quantityText == null)
                {
                    // สร้าง CountText dynamic สำหรับแสดงจำนวน (ใช้ฟอนต์เดียวกับ keyText)
                    GameObject countObj = new GameObject("CountText");
                    countObj.transform.SetParent(transform, false);
                    RectTransform rt = countObj.AddComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 0.42f);
                    rt.offsetMin = new Vector2(6f, 4f);
                    rt.offsetMax = new Vector2(-6f, 0f);

                    quantityText = countObj.AddComponent<TextMeshProUGUI>();
                    if (keyText != null && keyText.font != null)
                    {
                        quantityText.font = keyText.font;
                    }
                    quantityText.fontSize = 18f;
                    quantityText.fontStyle = FontStyles.Bold;
                    quantityText.color = new Color(1f, 0.9f, 0.2f, 1f);
                    quantityText.alignment = TextAlignmentOptions.BottomRight;
                    _quantityRoot = countObj;
                }
            }
            else if (_quantityRoot == null)
            {
                _quantityRoot = (quantityText.transform.parent != null && quantityText.transform.parent != transform)
                    ? quantityText.transform.parent.gameObject
                    : quantityText.gameObject;
            }

            // ป้องกันไม่ให้ Child components (รวมถึงป้ายตัวเลข Image / Amount) บล็อกการรับ Drop และ Click event บน Frame
            if (iconImage != null)
            {
                iconImage.raycastTarget = false;
                iconImage.preserveAspect = true;
            }
            if (keyText != null)
            {
                keyText.raycastTarget = false;
                if (keyText.transform.parent != null && keyText.transform.parent != transform)
                {
                    Image badgeImg = keyText.transform.parent.GetComponent<Image>();
                    if (badgeImg != null) badgeImg.raycastTarget = false;
                }
            }
            if (quantityText != null)
            {
                quantityText.raycastTarget = false;
                if (_quantityRoot != null && _quantityRoot != quantityText.gameObject)
                {
                    Image qtyBg = _quantityRoot.GetComponent<Image>();
                    if (qtyBg != null) qtyBg.raycastTarget = false;
                }
            }
            if (frameImage != null) frameImage.raycastTarget = true;
        }

        public void SetData(string itemName, Sprite icon, int count, bool isConsumable, bool isEquipped, bool isAvailableInInventory = true)
        {
            ResolveReferences();

            bool hasItem = !string.IsNullOrEmpty(itemName);
            bool isMissingOrZero = hasItem && !isAvailableInInventory;

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(hasItem && icon != null);
                if (icon != null)
                {
                    iconImage.sprite = icon;
                    iconImage.color = isMissingOrZero
                        ? new Color(1f, 1f, 1f, 0.5f)
                        : Color.white;
                }
                else
                {
                    iconImage.sprite = null;
                }
            }

            if (keyText != null)
            {
                keyText.text = $"{slotIndex + 1}";
            }

            if (quantityText != null)
            {
                // แสดง Amount เฉพาะไอเทมที่ซ้อนกันมากกว่า 1 ชิ้น (count > 1) และยังมีของอยู่ใน Inventory
                bool showAmount = hasItem && isAvailableInInventory && count > 1;
                GameObject qtyTarget = _quantityRoot != null ? _quantityRoot : quantityText.gameObject;
                if (qtyTarget != null) qtyTarget.SetActive(showAmount);
                if (showAmount)
                {
                    quantityText.text = $"{count}";
                }
            }

            if (frameImage != null)
            {
                if (isMissingOrZero)
                {
                    frameImage.color = new Color(1f, 1f, 1f, 0.5f); // ลดความจางเหลือ 50% เมื่อจำนวนเป็น 0 หรือไม่มีใน Inventory
                }
                else if (isEquipped)
                {
                    frameImage.color = new Color(1f, 0.92f, 0.35f, 1f); // ไฮไลต์สีทองเมื่อถืออยู่
                }
                else
                {
                    frameImage.color = hasItem ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.65f);
                }
            }

            transform.localScale = (isEquipped && !isMissingOrZero) ? new Vector3(1.08f, 1.08f, 1f) : Vector3.one;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (!string.IsNullOrEmpty(InventoryItemSlot.DraggedItemName))
            {
                InventoryItemSlot.ConsumedByDropTarget = true;
                string droppedItem = InventoryItemSlot.DraggedItemName;
                if (!QuickSlotController.IsItemQuickSlotEligible(droppedItem))
                {
                    Debug.LogWarning($"[QuickSlot] Cannot drop '{droppedItem}' onto Quick Slot {slotIndex + 1}: Item is not eligible (Ammo/Material cannot be quick-slotted)!");
                    return;
                }

                if (QuickSlotController.Instance != null)
                {
                    QuickSlotController.Instance.AssignSlot(slotIndex, droppedItem);
                }
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (QuickSlotController.Instance == null) return;

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                QuickSlotController.Instance.SelectSlot(slotIndex);
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                QuickSlotController.Instance.ClearSlot(slotIndex);
            }
        }
    }
}
