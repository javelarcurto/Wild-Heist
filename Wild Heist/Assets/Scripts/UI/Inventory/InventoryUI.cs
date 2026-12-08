using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

[RequireComponent(typeof(CanvasGroup))]
public class InventoryUI : MonoBehaviour
{
    [Header("UI Slots")]
    [SerializeField] private Image[] slotBorders = new Image[PlayerInventory.SlotCount];
    [SerializeField] private Image[] slotIcons = new Image[PlayerInventory.SlotCount];
    [SerializeField] private TextMeshProUGUI[] slotLabels = new TextMeshProUGUI[PlayerInventory.SlotCount];

    [Header("Disguise")]
    [SerializeField] private TextMeshProUGUI wearingLabel;

    [Header("Colors")]
    [SerializeField] private Color normalBorderColor = new Color(1f, 1f, 1f, 0.4f);
    [SerializeField] private Color selectedBorderColor = new Color(1f, 0.85f, 0.2f, 1f);

    private CanvasGroup canvasGroup;
    private PlayerInventory localInventory;
    private PlayerDisguise localDisguise;
    private bool isVisible;
    private bool hasLoggedMissingWearingLabel;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        SetVisibility(false, force: true);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void HandleLocaleChanged(Locale _)
    {
        RefreshAll();
    }

    private void Update()
    {
        UpdateLocalPlayerReference();

        bool shouldShow = localInventory != null && !IsCharacterSetupActive();
        SetVisibility(shouldShow);
    }

    private void OnDestroy()
    {
        UnbindInventory();
    }

    private void SetVisibility(bool visible, bool force = false)
    {
        if (!force && isVisible == visible)
            return;

        isVisible = visible;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private static bool IsCharacterSetupActive()
    {
        if (SessionSetupController.Instance != null &&
            SessionSetupController.Instance.IsSetupActive)
            return true;

        if (CharacterSelectionUI.Instance != null &&
            CharacterSelectionUI.Instance.IsOpen)
            return true;

        return false;
    }

    private void UpdateLocalPlayerReference()
    {
        PlayerController local = PlayerController.LocalInstance;
        PlayerInventory expected = local != null ? local.GetComponent<PlayerInventory>() : null;

        if (expected == localInventory)
            return;

        UnbindInventory();

        if (expected != null)
            BindInventory(expected);
    }

    private void BindInventory(PlayerInventory inv)
    {
        localInventory = inv;
        localInventory.OnSlotChanged += HandleSlotChanged;
        localInventory.OnSelectedSlotChanged += HandleSelectedSlotChanged;
        localDisguise = inv.GetComponent<PlayerDisguise>();
        if (localDisguise != null)
            localDisguise.OnWornDisguiseChanged += HandleWornDisguiseChanged;

        if (wearingLabel == null && localDisguise != null && !hasLoggedMissingWearingLabel)
        {
            hasLoggedMissingWearingLabel = true;
            PlayerDisguise.NotifyMissingWearingLabelOnce();
        }

        RefreshAll();
    }

    private void UnbindInventory()
    {
        if (localDisguise != null)
        {
            localDisguise.OnWornDisguiseChanged -= HandleWornDisguiseChanged;
            localDisguise = null;
        }

        if (localInventory == null)
            return;

        localInventory.OnSlotChanged -= HandleSlotChanged;
        localInventory.OnSelectedSlotChanged -= HandleSelectedSlotChanged;
        localInventory = null;
    }

    private void HandleWornDisguiseChanged(int itemId)
    {
        RefreshWearingLabel();
    }

    private void RefreshWearingLabel()
    {
        if (wearingLabel == null)
            return;

        if (localDisguise == null || !localDisguise.IsWearing)
        {
            wearingLabel.text = string.Empty;
            return;
        }

        DisguiseData def = PlayerDisguise.GetDisguiseDefinition(localDisguise.WornDisguiseItemId);
        wearingLabel.text = def != null
            ? LocalizationHelper.Format("Items", "INVENTORY_WEARING", "Wearing: {0}", def.GetLocalizedDisguiseName())
            : LocalizationHelper.Get("Items", "INVENTORY_WEARING_GENERIC", "Wearing: Disguise");
    }

    private void HandleSlotChanged(int slotIndex, int newItemId)
    {
        UpdateSlotVisual(slotIndex);
    }

    private void HandleSelectedSlotChanged(int newSelectedSlot)
    {
        RefreshLabelsAndBorders();
    }

    private void RefreshAll()
    {
        if (localInventory == null) return;

        for (int i = 0; i < PlayerInventory.SlotCount; i++)
            UpdateSlotIcon(i);

        RefreshLabelsAndBorders();
        RefreshWearingLabel();
    }

    private void RefreshLabelsAndBorders()
    {
        if (localInventory == null) return;
        int selected = localInventory.SelectedSlotIndex;

        for (int i = 0; i < PlayerInventory.SlotCount; i++)
        {
            if (slotBorders[i] != null)
                slotBorders[i].color = (i == selected) ? selectedBorderColor : normalBorderColor;

            if (slotLabels[i] != null)
            {
                if (i == selected)
                {
                    ItemData def = GetItemDefinition(localInventory.GetSlotItemId(i));
                    slotLabels[i].text = def != null ? def.GetLocalizedName() : string.Empty;
                }
                else
                    slotLabels[i].text = string.Empty;
            }
        }
    }

    private void UpdateSlotVisual(int slotIndex)
    {
        if (localInventory == null || slotIndex < 0 || slotIndex >= PlayerInventory.SlotCount)
            return;

        UpdateSlotIcon(slotIndex);
        RefreshLabelsAndBorders();
    }

    private void UpdateSlotIcon(int slotIndex)
    {
        if (localInventory == null || slotIcons[slotIndex] == null)
            return;

        ItemData def = GetItemDefinition(localInventory.GetSlotItemId(slotIndex));

        if (def != null && def.Icon != null)
        {
            slotIcons[slotIndex].sprite  = def.Icon;
            slotIcons[slotIndex].enabled = true;
        }
        else
        {
            slotIcons[slotIndex].sprite  = null;
            slotIcons[slotIndex].enabled = false;
        }
    }

    private static ItemData GetItemDefinition(int itemId)
    {
        if (itemId <= 0 || ItemRegistry.Instance == null)
            return null;

        return ItemRegistry.Instance.GetItem(itemId);
    }
}