using System;
using Unity.Netcode;
using UnityEngine;

public class LootValueManager : NetworkBehaviour
{
    #region Singleton & Lifecycle

    public static LootValueManager Instance { get; private set; }

    private readonly NetworkVariable<int> totalLootValue = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public int TotalLootValue => totalLootValue.Value;
    public event Action<int, int> OnTotalLootValueChanged;
    public event Action<string, int> OnLootDeliveredFeedback;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        totalLootValue.OnValueChanged += HandleTotalLootValueChanged;
    }

    public override void OnNetworkDespawn()
    {
        totalLootValue.OnValueChanged -= HandleTotalLootValueChanged;
        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
    }

    #endregion
    #region Server Operations

    public void AddLootValueServer(int amount, string itemName = null)
    {
        if (!IsServer || amount <= 0)
            return;

        totalLootValue.Value += amount;

        if (!string.IsNullOrEmpty(itemName))
            NotifyLootDeliveredClientRpc(itemName, amount);
    }

    public void ResetLootServer()
    {
        if (!IsServer)
            return;

        totalLootValue.Value = 0;
    }

    #endregion
    #region Synchronization & Feedback

    private void HandleTotalLootValueChanged(int previousValue, int newValue)
    {
        OnTotalLootValueChanged?.Invoke(previousValue, newValue);
    }

    [ClientRpc]
    private void NotifyLootDeliveredClientRpc(string itemName, int amount)
    {
        OnLootDeliveredFeedback?.Invoke(itemName, amount);
    }

    #endregion
}