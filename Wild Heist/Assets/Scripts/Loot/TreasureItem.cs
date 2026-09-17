using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class TreasureItem : NetworkBehaviour
{
    #region Settings & References

    [Header("References")]
    [SerializeField] private TreasureItemData itemData;
    [SerializeField] private bool showValueInPrompt = true;

    private readonly NetworkVariable<int> currentValue = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isDelivered = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Carryable carryable;
    private Interactable interactable;
    private Rigidbody objectRigidbody;

    public TreasureItemData ItemData => itemData;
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

            if (itemData != null && objectRigidbody != null)
                objectRigidbody.mass = Mathf.Max(itemData.Weight, 0.1f);
        }

        UpdatePrompt();
    }

    public override void OnNetworkDespawn()
    {
        currentValue.OnValueChanged -= HandleValueChanged;
        isDelivered.OnValueChanged -= HandleDeliveredChanged;
        base.OnNetworkDespawn();
    }

    #endregion
    #region Initialization & Validation

    public void InitializeServer(TreasureItemData data, int? specificValue = null)
    {
        if (!IsServer)
            return;

        itemData = data;

        if (data != null)
        {
            currentValue.Value = specificValue ?? data.GenerateRandomValue();

            if (objectRigidbody != null)
                objectRigidbody.mass = Mathf.Max(data.Weight, 0.1f);
        }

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

    private void UpdatePrompt()
    {
        if (interactable == null)
            return;

        string name = (itemData != null) ? itemData.ItemName : "Item";

        if (isDelivered.Value)
        {
            interactable.PromptMessage = $"Pick up {name} (Entregue)";
        }
        else
        {
            if (showValueInPrompt && currentValue.Value > 0)
                interactable.PromptMessage = $"Pick up {name} (${currentValue.Value})";
            else
                interactable.PromptMessage = $"Pick up {name}";
        }
    }

    #endregion
}