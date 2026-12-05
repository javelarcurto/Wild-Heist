using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Legacy worn-disguise item id kept for InventoryUI / dialogue fallbacks.
/// Active disguise gameplay uses <see cref="PlayerInfiltrator"/> (cycle / collect).
/// </summary>
[RequireComponent(typeof(PlayerInventory))]
public class PlayerDisguise : NetworkBehaviour
{
    private readonly NetworkVariable<int> wornDisguiseItemId = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private static bool hasLoggedMissingWearingLabel;

    public int WornDisguiseItemId => wornDisguiseItemId.Value;
    public bool IsWearing => wornDisguiseItemId.Value > 0;
    public event Action<int> OnWornDisguiseChanged;

    public static bool IsDisguiseItem(int itemId)
    {
        if (itemId <= 0 || ItemRegistry.Instance == null)
            return false;

        return ItemRegistry.Instance.GetItem(itemId) is DisguiseData;
    }

    public static DisguiseData GetDisguiseDefinition(int itemId)
    {
        if (itemId <= 0 || ItemRegistry.Instance == null)
            return null;

        return ItemRegistry.Instance.GetItem(itemId) as DisguiseData;
    }

    private void Awake()
    {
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
