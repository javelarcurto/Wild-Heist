using System;
using Unity.Netcode;
using UnityEngine;

public class PlayerInventory : NetworkBehaviour
{
    public const int SlotCount = 3;

    #region State & Network Variables

    [Header("Visual Point")]
    [SerializeField] private Transform itemHoldPoint;

    private readonly NetworkVariable<int> slot0 = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<int> slot1 = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<int> slot2 = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<int> selectedSlot = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public int SelectedSlotIndex => selectedSlot.Value;
    public Transform ItemHoldPoint => itemHoldPoint;

    public event Action<int, int> OnSlotChanged;
    public event Action<int> OnSelectedSlotChanged;
    public event Action<float> OnInventoryWeightChanged;

    private PlayerCarry playerCarry;
    private PlayerController playerController;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        playerCarry = GetComponent<PlayerCarry>();
        playerController = GetComponent<PlayerController>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        slot0.OnValueChanged += HandleSlot0Changed;
        slot1.OnValueChanged += HandleSlot1Changed;
        slot2.OnValueChanged += HandleSlot2Changed;
        selectedSlot.OnValueChanged += HandleSelectedSlotChanged;

        OnSelectedSlotChanged?.Invoke(selectedSlot.Value);
        OnSlotChanged?.Invoke(0, slot0.Value);
        OnSlotChanged?.Invoke(1, slot1.Value);
        OnSlotChanged?.Invoke(2, slot2.Value);
        OnInventoryWeightChanged?.Invoke(GetTotalInventoryWeight());
    }

    public override void OnNetworkDespawn()
    {
        slot0.OnValueChanged -= HandleSlot0Changed;
        slot1.OnValueChanged -= HandleSlot1Changed;
        slot2.OnValueChanged -= HandleSlot2Changed;
        selectedSlot.OnValueChanged -= HandleSelectedSlotChanged;

        base.OnNetworkDespawn();
    }

    private void HandleSlot0Changed(int prev, int current)
    {
        OnSlotChanged?.Invoke(0, current);
        OnInventoryWeightChanged?.Invoke(GetTotalInventoryWeight());
    }

    private void HandleSlot1Changed(int prev, int current)
    {
        OnSlotChanged?.Invoke(1, current);
        OnInventoryWeightChanged?.Invoke(GetTotalInventoryWeight());
    }

    private void HandleSlot2Changed(int prev, int current)
    {
        OnSlotChanged?.Invoke(2, current);
        OnInventoryWeightChanged?.Invoke(GetTotalInventoryWeight());
    }

    private void HandleSelectedSlotChanged(int prev, int current) => OnSelectedSlotChanged?.Invoke(current);

    #endregion
    #region Queries

    public int GetSlotItemId(int slotIndex)
    {
        return slotIndex switch
        {
            0 => slot0.Value,
            1 => slot1.Value,
            2 => slot2.Value,
            _ => 0
        };
    }

    public int GetEquippedItemId()
    {
        int current = selectedSlot.Value;
        if (current >= 0 && current < SlotCount)
            return GetSlotItemId(current);

        return 0;
    }

    public bool IsSlotEmpty(int slotIndex)
    {
        return GetSlotItemId(slotIndex) == 0;
    }

    public bool IsInventoryFull()
    {
        return slot0.Value != 0 && slot1.Value != 0 && slot2.Value != 0;
    }

    public bool CanStoreAdditionalItem(ItemData item)
    {
        if (item == null || item.ItemId <= 0)
            return false;

        if (FindFirstEmptySlot() == -1)
            return false;

        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController != null && !playerController.CanCarryAdditionalWeight(item.Weight))
            return false;

        return true;
    }

    public int FindFirstEmptySlot()
    {
        if (slot0.Value == 0) return 0;
        if (slot1.Value == 0) return 1;
        if (slot2.Value == 0) return 2;
        return -1;
    }

    public float GetSlotItemWeight(int slotIndex)
    {
        int itemId = GetSlotItemId(slotIndex);
        if (itemId <= 0)
            return 0f;

        ItemData def = ItemRegistry.Instance != null ? ItemRegistry.Instance.GetItem(itemId) : null;
        return def != null ? def.Weight : 0f;
    }

    public float GetTotalInventoryWeight()
    {
        float total = 0f;
        for (int i = 0; i < SlotCount; i++)
        {
            total += GetSlotItemWeight(i);
        }
        return total;
    }

    #endregion
    #region Client Actions

    public void SelectSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
            return;

        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController != null && !playerController.IsLocallyControlled)
            return;

        RequestSelectOrStoreSlotServerRpc(slotIndex);
    }

    public void DropSelectedItem()
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController != null && !playerController.IsLocallyControlled)
            return;

        int currentSlot = selectedSlot.Value;
        if (currentSlot < 0 || currentSlot >= SlotCount || IsSlotEmpty(currentSlot))
            return;

        RequestDropSlotServerRpc(currentSlot);
    }

    public void ThrowSelectedItem(float chargeNormalized, Vector3 aimDirection)
    {
        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerController != null && !playerController.IsLocallyControlled)
            return;

        int currentSlot = selectedSlot.Value;
        if (currentSlot < 0 || currentSlot >= SlotCount || IsSlotEmpty(currentSlot))
            return;

        RequestThrowSlotServerRpc(currentSlot, Mathf.Clamp01(chargeNormalized), aimDirection);
    }

    #endregion
    #region Server Logic

    private void SetSlotItemIdServer(int slotIndex, int itemId)
    {
        if (!IsServer) return;

        switch (slotIndex)
        {
            case 0: slot0.Value = itemId; break;
            case 1: slot1.Value = itemId; break;
            case 2: slot2.Value = itemId; break;
        }
    }

    public void ClearSlotServer(int slotIndex)
    {
        if (!IsServer)
            return;

        SetSlotItemIdServer(slotIndex, 0);
    }

    public void ClearSelectedSlotServer()
    {
        if (!IsServer)
            return;

        selectedSlot.Value = -1;
    }

    public bool TryStoreItemServer(int slotIndex, int itemId)
    {
        if (!IsServer || itemId <= 0 || slotIndex < 0 || slotIndex >= SlotCount)
            return false;

        if (!IsSlotEmpty(slotIndex))
            return false;

        SetSlotItemIdServer(slotIndex, itemId);
        return true;
    }

    [ServerRpc]
    private void RequestSelectOrStoreSlotServerRpc(int targetSlotIndex, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (targetSlotIndex < 0 || targetSlotIndex >= SlotCount)
            return;

        if (playerCarry == null)
            playerCarry = GetComponent<PlayerCarry>();

        if (playerCarry != null && playerCarry.IsCarrying())
        {
            Carryable carried = playerCarry.GetCarriedObject();
            if (carried != null && carried.TryGetComponent<StorableItem>(out var storable) && storable.CanStoreInInventory)
            {
                if (!storable.HasValidDefinition() || storable.ItemId <= 0)
                {
                    selectedSlot.Value = targetSlotIndex;
                    return;
                }

                int itemToStoreId = storable.ItemId;

                if (IsSlotEmpty(targetSlotIndex))
                {
                    DespawnAndClearCarriedServer(carried);
                    SetSlotItemIdServer(targetSlotIndex, itemToStoreId);
                    selectedSlot.Value = targetSlotIndex;
                    return;
                }

                int firstEmpty = FindFirstEmptySlot();
                if (firstEmpty != -1)
                {
                    DespawnAndClearCarriedServer(carried);
                    SetSlotItemIdServer(firstEmpty, itemToStoreId);
                    selectedSlot.Value = targetSlotIndex;
                    return;
                }

                return;
            }
            else
            {
                selectedSlot.Value = selectedSlot.Value == targetSlotIndex ? -1 : targetSlotIndex;
                return;
            }
        }

        selectedSlot.Value = selectedSlot.Value == targetSlotIndex ? -1 : targetSlotIndex;
    }

    private void DespawnAndClearCarriedServer(Carryable carried)
    {
        if (carried == null || !IsServer) return;

        if (playerCarry != null)
            playerCarry.ClearCarriedObjectServer();

        if (carried.TryGetComponent<NetworkObject>(out var netObj) && netObj.IsSpawned)
            netObj.Despawn(true);
    }

    [ServerRpc]
    private void RequestDropSlotServerRpc(int slotIndex, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (!TryGetSlotItemDefinition(slotIndex, out ItemData def)) return;

        Vector3 dropPos = CalculateSafeDropPosition();
        SpawnAndClearSlotServer(slotIndex, def, dropPos, transform.rotation, out _);
    }

    [ServerRpc]
    private void RequestThrowSlotServerRpc(int slotIndex, float chargeNormalized, Vector3 aimDirection, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (!TryGetSlotItemDefinition(slotIndex, out ItemData def)) return;

        Transform holdPoint = playerCarry != null ? playerCarry.CarryHoldPoint : null;
        Vector3 releasePos = ThrowPhysicsUtility.CalculateSafeThrowReleasePosition(transform, GetComponent<Collider>(), holdPoint);

        if (!SpawnAndClearSlotServer(slotIndex, def, releasePos, transform.rotation, out GameObject spawned))
            return;

        if (spawned.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic)
        {
            float weight = def.Weight;
            if (spawned.TryGetComponent<Carryable>(out var carryable))
                weight = carryable.GetWeight();

            rb.linearVelocity = ThrowPhysicsUtility.CalculateThrowVelocity(aimDirection, transform.forward, chargeNormalized, weight);
            rb.angularVelocity = ThrowPhysicsUtility.CalculateThrowAngularVelocity(transform, chargeNormalized, weight);
        }
    }

    private bool TryGetSlotItemDefinition(int slotIndex, out ItemData def)
    {
        def = null;
        if (slotIndex < 0 || slotIndex >= SlotCount) return false;

        int itemIdToDrop = GetSlotItemId(slotIndex);
        if (itemIdToDrop <= 0) return false;

        def = ItemRegistry.Instance != null ? ItemRegistry.Instance.GetItem(itemIdToDrop) : null;
        return def != null && def.WorldPrefab != null;
    }

    private bool SpawnAndClearSlotServer(int slotIndex, ItemData def, Vector3 spawnPos, Quaternion spawnRot, out GameObject spawned)
    {
        spawned = Instantiate(def.WorldPrefab, spawnPos, spawnRot);
        if (spawned.TryGetComponent<NetworkObject>(out var netObj))
        {
            netObj.Spawn(true);

            if (spawned.TryGetComponent<Carryable>(out var carryable))
            {
                Collider playerCol = GetComponent<Collider>();
                if (playerCol != null)
                    carryable.StartSafeDropWindow(playerCol);
            }

            SetSlotItemIdServer(slotIndex, 0);
            return true;
        }

        Destroy(spawned);
        spawned = null;
        return false;
    }

    private Vector3 CalculateSafeDropPosition()
    {
        Collider playerCol = GetComponent<Collider>();
        float playerRadius = (playerCol is CapsuleCollider cap) ? cap.radius * transform.lossyScale.x : 0.6f;
        float forwardDist = Mathf.Max(1.2f, playerRadius + 0.8f);

        Vector3 bestPos = transform.position + transform.forward * forwardDist + Vector3.up * 0.2f;

        if (Physics.Raycast(bestPos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
            bestPos.y = hit.point.y + 0.1f;

        return bestPos;
    }

    #endregion
}