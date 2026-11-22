using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>Server: equips/unequips infiltrator disguises via hold Interact. Worn disguise does not occupy an inventory slot.</summary>
[RequireComponent(typeof(PlayerInventory))]
public class PlayerDisguise : NetworkBehaviour
{
    public enum HoldAction
    {
        None,
        Equip,
        Unequip
    }

    [SerializeField, Min(0.1f)] private float holdDuration = 2f;

    private readonly NetworkVariable<int> wornDisguiseItemId = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private PlayerInventory inventory;
    private PlayerController playerController;
    private PlayerNetworkController networkController;
    private static bool hasLoggedMissingWearingLabel;

    public float HoldDuration => holdDuration;
    public int WornDisguiseItemId => wornDisguiseItemId.Value;
    public bool IsWearing => wornDisguiseItemId.Value > 0;
    public event Action<int> OnWornDisguiseChanged;

    public static bool IsDisguiseItem(int itemId)
    {
        if (itemId <= 0 || ItemDatabase.Instance == null)
            return false;

        return ItemDatabase.Instance.GetItem(itemId) is DisguiseDefinition;
    }

    public static DisguiseDefinition GetDisguiseDefinition(int itemId)
    {
        if (itemId <= 0 || ItemDatabase.Instance == null)
            return null;

        return ItemDatabase.Instance.GetItem(itemId) as DisguiseDefinition;
    }

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        playerController = GetComponent<PlayerController>();
        networkController = GetComponent<PlayerNetworkController>();

        if (!PlayerInfiltrator.IsInfiltrator(gameObject))
            Debug.LogError($"[{nameof(PlayerDisguise)}] '{name}' has no {nameof(PlayerInfiltrator)}. Disguise only belongs on the infiltrator.");
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        wornDisguiseItemId.OnValueChanged += HandleWornChanged;
        OnWornDisguiseChanged?.Invoke(wornDisguiseItemId.Value);
    }

    public override void OnNetworkDespawn()
    {
        wornDisguiseItemId.OnValueChanged -= HandleWornChanged;
        base.OnNetworkDespawn();
    }

    private void HandleWornChanged(int previous, int current)
    {
        OnWornDisguiseChanged?.Invoke(current);
    }

    public HoldAction GetAvailableAction()
    {
        if (!PlayerInfiltrator.IsInfiltrator(gameObject))
            return HoldAction.None;

        if (playerController != null && (playerController.IsInputBlocked || playerController.IsImprisoned))
            return HoldAction.None;

        if (inventory == null)
            return HoldAction.None;

        int selectedId = inventory.GetEquippedItemId();
        if (IsDisguiseItem(selectedId))
            return HoldAction.Equip;

        if (IsWearing && inventory.FindFirstEmptySlot() != -1)
            return HoldAction.Unequip;

        return HoldAction.None;
    }

    public string GetHoldPrompt()
    {
        HoldAction action = GetAvailableAction();
        if (action == HoldAction.Equip)
        {
            DisguiseDefinition def = GetDisguiseDefinition(inventory.GetEquippedItemId());
            string name = def != null ? def.ItemName : "disguise";
            return $"Equip {name}";
        }

        if (action == HoldAction.Unequip)
            return "Remove disguise";

        return string.Empty;
    }

    public void RequestCompleteHold(HoldAction action)
    {
        if (action == HoldAction.None)
            return;

        if (playerController != null && !playerController.IsLocallyControlled)
            return;

        CompleteHoldServerRpc((byte)action);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void CompleteHoldServerRpc(byte actionByte, RpcParams rpcParams = default)
    {
        if (networkController == null || networkController.ControllingClientId != rpcParams.Receive.SenderClientId)
            return;

        if (!PlayerInfiltrator.IsInfiltrator(gameObject))
            return;

        HoldAction action = (HoldAction)actionByte;
        if (action == HoldAction.Equip)
            ServerEquipSelected();
        else if (action == HoldAction.Unequip)
            ServerUnequipToSlot();
    }

    private void ServerEquipSelected()
    {
        if (!IsServer || inventory == null)
            return;

        int slot = inventory.SelectedSlotIndex;
        int selectedId = inventory.GetSlotItemId(slot);
        DisguiseDefinition next = GetDisguiseDefinition(selectedId);
        if (next == null)
            return;

        int previousWorn = wornDisguiseItemId.Value;
        inventory.ClearSlotServer(slot);
        wornDisguiseItemId.Value = selectedId;

        if (previousWorn > 0 && !inventory.TryStoreItemServer(slot, previousWorn))
            Debug.LogError($"[{nameof(PlayerDisguise)}] '{name}' failed to store previous disguise {previousWorn} into freed slot {slot}.");
    }

    private void ServerUnequipToSlot()
    {
        if (!IsServer || inventory == null)
            return;

        if (!IsWearing)
            return;

        int targetSlot = inventory.SelectedSlotIndex;
        if (!inventory.IsSlotEmpty(targetSlot))
            targetSlot = inventory.FindFirstEmptySlot();

        if (targetSlot < 0)
            return;

        int wornId = wornDisguiseItemId.Value;
        if (!inventory.TryStoreItemServer(targetSlot, wornId))
            return;

        wornDisguiseItemId.Value = 0;
    }

    public static void NotifyMissingWearingLabelOnce()
    {
        if (hasLoggedMissingWearingLabel)
            return;

        hasLoggedMissingWearingLabel = true;
        Debug.LogError($"[{nameof(PlayerDisguise)}] InventoryUI has no wearing label assigned. Assign a TextMeshProUGUI for 'Wearing: {{name}}'.");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasLoggedMissingWearingLabel = false;
    }
}
