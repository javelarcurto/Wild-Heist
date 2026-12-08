using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using WildHeist.Localization;

[RequireComponent(typeof(NetworkObject))]
public class LootObject : NetworkBehaviour
{
    #region Settings & References

    [Header("References")]
    [SerializeField] private LootData itemData;
    [SerializeField] private bool showValueInPrompt = true;

    private readonly NetworkVariable<int> currentValue = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isDelivered = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Carryable carryable;
    private Interactable interactable;
    private Rigidbody objectRigidbody;

    public LootData ItemData => itemData;
    public int CurrentValue => currentValue.Value;
    public bool IsDelivered => isDelivered.Value;
    public Carryable Carryable => carryable;

    #endregion
    #region Lifecycle & Network

    private void Awake()
    {
        carryable = GetComponent<Carryable>();
        interactable = GetComponent<Interactable>();
        objectRigidbody = GetComponent<Rigidbody>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        currentValue.OnValueChanged += HandleValueChanged;
        isDelivered.OnValueChanged += HandleDeliveredChanged;

        if (IsServer)
        {
            if (currentValue.Value == 0 && itemData != null)
                currentValue.Value = itemData.GenerateRandomValue();
        }

        UpdatePrompt();
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    public override void OnNetworkDespawn()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        currentValue.OnValueChanged -= HandleValueChanged;
        isDelivered.OnValueChanged -= HandleDeliveredChanged;
        base.OnNetworkDespawn();
    }

    #endregion
    #region Initialization & Validation

    public void InitializeServer(LootData data, int? specificValue = null)
    {
        if (!IsServer)
            return;

        itemData = data;

        if (data != null)
            currentValue.Value = specificValue ?? data.GenerateRandomValue();

        UpdatePrompt();
    }

    public bool TryDeliverServer(out int deliveredValue)
    {
        deliveredValue = 0;

        if (!IsServer)
            return false;

        if (isDelivered.Value)
            return false;

        isDelivered.Value = true;
        deliveredValue = currentValue.Value;
        return true;
    }

    #endregion
    #region Prompt & Visual

    private void HandleValueChanged(int previousValue, int newValue)
    {
        UpdatePrompt();
    }

    private void HandleDeliveredChanged(bool previousState, bool newState)
    {
        UpdatePrompt();
    }

    private void HandleLocaleChanged(Locale _)
    {
        UpdatePrompt();
    }

    private void UpdatePrompt()
    {
        if (interactable == null)
            return;

        string itemName = (itemData != null) ? itemData.GetLocalizedName() : LocalizationHelper.GetUI("ITEM_GENERIC", "Item");

        if (isDelivered.Value)
        {
            interactable.PromptMessage = LocalizationHelper.FormatUI("INTERACT_PICKUP_ITEM_DELIVERED", "Pick up {0} (Delivered)", itemName);
        }
        else
        {
            if (showValueInPrompt && currentValue.Value > 0)
                interactable.PromptMessage = LocalizationHelper.FormatUI("INTERACT_PICKUP_ITEM_VALUE", "Pick up {0} (${1})", itemName, currentValue.Value);
            else
                interactable.PromptMessage = LocalizationHelper.FormatUI("INTERACT_PICKUP_ITEM", "Pick up {0}", itemName);
        }
    }

    #endregion
}