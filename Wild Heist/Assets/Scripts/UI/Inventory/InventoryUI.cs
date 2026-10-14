using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventoryUI : MonoBehaviour
{
    [Header("UI Slots")]
    [SerializeField] private Image[] slotBorders = new Image[PlayerInventory.SlotCount];
    [SerializeField] private Image[] slotIcons = new Image[PlayerInventory.SlotCount];
    [SerializeField] private TextMeshProUGUI[] slotLabels = new TextMeshProUGUI[PlayerInventory.SlotCount];

    [Header("Colors")]
    [SerializeField] private Color normalBorderColor = new Color(1f, 1f, 1f, 0.4f);
    [SerializeField] private Color selectedBorderColor = new Color(1f, 0.85f, 0.2f, 1f);

    private PlayerInventory localInventory;

    private void Start()
    {
        EnsureUI();
    }

    private void Update()
    {
        if (localInventory == null)
        {
            if (PlayerController.LocalInstance != null)
            {
                localInventory = PlayerController.LocalInstance.GetComponent<PlayerInventory>();
                if (localInventory != null)
                {
                    localInventory.OnSlotChanged += HandleSlotChanged;
                    localInventory.OnSelectedSlotChanged += HandleSelectedSlotChanged;
                    RefreshAll();
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (localInventory != null)
        {
            localInventory.OnSlotChanged -= HandleSlotChanged;
            localInventory.OnSelectedSlotChanged -= HandleSelectedSlotChanged;
        }
    }

    private void HandleSlotChanged(int slotIndex, int newItemId)
    {
        UpdateSlotVisual(slotIndex);
    }

    private void HandleSelectedSlotChanged(int newSelectedSlot)
    {
        RefreshBorders();
    }

    private void RefreshAll()
    {
        if (localInventory == null) return;
        for (int i = 0; i < PlayerInventory.SlotCount; i++)
        {
            UpdateSlotVisual(i);
        }
        RefreshBorders();
    }

    private void RefreshBorders()
    {
        if (localInventory == null) return;
        int selected = localInventory.SelectedSlotIndex;

        for (int i = 0; i < PlayerInventory.SlotCount; i++)
        {
            if (slotBorders[i] != null)
                slotBorders[i].color = (i == selected) ? selectedBorderColor : normalBorderColor;
        }
    }

    private void UpdateSlotVisual(int slotIndex)
    {
        if (localInventory == null || slotIndex < 0 || slotIndex >= PlayerInventory.SlotCount)
            return;

        int itemId = localInventory.GetSlotItemId(slotIndex);
        ItemDefinition def = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItem(itemId) : null;

        if (slotIcons[slotIndex] != null)
        {
            if (def != null && def.Icon != null)
            {
                slotIcons[slotIndex].sprite = def.Icon;
                slotIcons[slotIndex].gameObject.SetActive(true);
            }
            else
                slotIcons[slotIndex].gameObject.SetActive(false);
        }

        if (slotLabels[slotIndex] != null)
        {
            if (def != null)
                slotLabels[slotIndex].text = $"{slotIndex + 1}: {def.ItemName}";
            
            else
                slotLabels[slotIndex].text = $"{slotIndex + 1}";
        }
    }

    private void EnsureUI()
    {
        if (slotBorders[0] == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("InventoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasObj.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                transform.SetParent(canvasObj.transform, false);
            }

            RectTransform containerRect = GetComponent<RectTransform>();
            if (containerRect == null)
                containerRect = gameObject.AddComponent<RectTransform>();

            containerRect.anchorMin = new Vector2(0.5f, 0f);
            containerRect.anchorMax = new Vector2(0.5f, 0f);
            containerRect.pivot = new Vector2(0.5f, 0f);
            containerRect.anchoredPosition = new Vector2(0f, 25f);
            containerRect.sizeDelta = new Vector2(240f, 70f);

            for (int i = 0; i < PlayerInventory.SlotCount; i++)
            {
                GameObject slotObj = new GameObject($"Slot_{i + 1}");
                slotObj.transform.SetParent(transform, false);

                RectTransform slotRect = slotObj.AddComponent<RectTransform>();
                slotRect.sizeDelta = new Vector2(65f, 65f);
                slotRect.anchoredPosition = new Vector2((i - 1) * 75f, 32.5f);

                Image borderImg = slotObj.AddComponent<Image>();
                borderImg.color = (i == 0) ? selectedBorderColor : normalBorderColor;
                slotBorders[i] = borderImg;

                GameObject labelObj = new GameObject("Label");
                labelObj.transform.SetParent(slotObj.transform, false);
                RectTransform labelRect = labelObj.AddComponent<RectTransform>();
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.sizeDelta = Vector2.zero;

                TextMeshProUGUI labelText = labelObj.AddComponent<TextMeshProUGUI>();
                labelText.text = $"{i + 1}";
                labelText.fontSize = 14;
                labelText.alignment = TextAlignmentOptions.Center;
                labelText.color = Color.white;
                slotLabels[i] = labelText;
            }
        }
    }
}