using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;


[DisallowMultipleComponent]
public class PlayerInfiltrator : NetworkBehaviour
{
    [Header("Cycle Settings")]
    [SerializeField] private bool includeNoneInCycle = true;

    private readonly NetworkVariable<int> activeDisguiseId = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkList<int> collectedDisguises = new NetworkList<int>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    
    private int localActiveDisguiseId = 0;
    private readonly List<int> localCollectedDisguises = new List<int>();
    private PlayerNetworkController networkController;

    public int ActiveDisguiseId
    {
        get
        {
            if (IsSpawned)
                return activeDisguiseId.Value;
            return localActiveDisguiseId;
        }
    }

    public bool HasActiveDisguise => ActiveDisguiseId > 0;

    public int CollectedCount
    {
        get
        {
            if (IsSpawned)
                return collectedDisguises.Count;
            return localCollectedDisguises.Count;
        }
    }

    public bool IncludeNoneInCycle => includeNoneInCycle;
    public event Action<int> OnActiveDisguiseChanged;
    public event Action OnDisguisesChanged;

    private void Awake()
    {
        networkController = GetComponent<PlayerNetworkController>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        activeDisguiseId.OnValueChanged += HandleActiveDisguiseValueChanged;
        collectedDisguises.OnListChanged += HandleCollectedDisguisesChanged;

        OnActiveDisguiseChanged?.Invoke(activeDisguiseId.Value);
        OnDisguisesChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        activeDisguiseId.OnValueChanged -= HandleActiveDisguiseValueChanged;
        collectedDisguises.OnListChanged -= HandleCollectedDisguisesChanged;

        base.OnNetworkDespawn();
    }

    private void HandleActiveDisguiseValueChanged(int prev, int current)
    {
        OnActiveDisguiseChanged?.Invoke(current);
    }

    private void HandleCollectedDisguisesChanged(NetworkListEvent<int> changeEvent)
    {
        OnDisguisesChanged?.Invoke();
    }

    #region Queries

    public static bool IsInfiltrator(GameObject candidate)
    {
        if (candidate == null)
            return false;

        return candidate.GetComponentInParent<PlayerInfiltrator>() != null ||
               candidate.GetComponentInChildren<PlayerInfiltrator>() != null;
    }

    public static bool TryGetInfiltrator(GameObject candidate, out PlayerInfiltrator infiltrator)
    {
        if (candidate != null)
        {
            infiltrator = candidate.GetComponentInParent<PlayerInfiltrator>() ?? candidate.GetComponentInChildren<PlayerInfiltrator>();
            return infiltrator != null;
        }

        infiltrator = null;
        return false;
    }

    public bool HasDisguise(int disguiseId)
    {
        if (disguiseId <= 0)
            return false;

        if (IsSpawned)
        {
            for (int i = 0; i < collectedDisguises.Count; i++)
            {
                if (collectedDisguises[i] == disguiseId)
                    return true;
            }
        }
        else
        {
            return localCollectedDisguises.Contains(disguiseId);
        }

        return false;
    }

    public int GetDisguiseAt(int index)
    {
        if (IsSpawned)
        {
            if (index >= 0 && index < collectedDisguises.Count)
                return collectedDisguises[index];
        }
        else
        {
            if (index >= 0 && index < localCollectedDisguises.Count)
                return localCollectedDisguises[index];
        }

        return 0;
    }

    #endregion
    #region Client Actions

    public void CycleNextDisguise()
    {
        if (networkController != null && !networkController.IsLocallyControlled)
            return;

        if (CollectedCount == 0)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (IsServer)
                CycleDisguiseServer();
            else
                RequestCycleDisguiseRpc();
        }
        else
        {
            CycleDisguiseLocal();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestCycleDisguiseRpc(RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        if (networkController != null && networkController.ControllingClientId != senderClientId)
            return;

        CycleDisguiseServer();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestAddDisguiseRpc(int disguiseId, ulong pickupNetId = 0)
    {
        AddDisguiseServer(disguiseId);

        if (pickupNetId != 0 && NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(pickupNetId, out var pickupNetObj))
        {
            pickupNetObj.Despawn(true);
        }
    }

    #endregion
    #region Server & Local Logic

    public bool AddDisguiseServer(int disguiseId, bool autoEquipIfNone = true)
    {
        if (disguiseId <= 0)
            return false;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (!IsServer)
                return false;

            if (!HasDisguise(disguiseId))
                collectedDisguises.Add(disguiseId);

            if (autoEquipIfNone && activeDisguiseId.Value == 0)
                activeDisguiseId.Value = disguiseId;
        }
        else
        {
            if (!localCollectedDisguises.Contains(disguiseId))
                localCollectedDisguises.Add(disguiseId);

            if (autoEquipIfNone && localActiveDisguiseId == 0)
                localActiveDisguiseId = disguiseId;

            OnActiveDisguiseChanged?.Invoke(localActiveDisguiseId);
            OnDisguisesChanged?.Invoke();
        }

        return true;
    }

    public bool EquipDisguiseServer(int disguiseId)
    {
        if (disguiseId != 0 && !HasDisguise(disguiseId))
            return false;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (!IsServer)
                return false;

            activeDisguiseId.Value = disguiseId;
        }
        else
        {
            localActiveDisguiseId = disguiseId;
            OnActiveDisguiseChanged?.Invoke(localActiveDisguiseId);
        }

        return true;
    }

    public void CycleDisguiseServer()
    {
        if (!IsServer)
            return;

        int count = collectedDisguises.Count;
        if (count == 0)
        {
            activeDisguiseId.Value = 0;
            return;
        }

        if (count == 1)
        {
            if (includeNoneInCycle)
                activeDisguiseId.Value = (activeDisguiseId.Value == 0) ? collectedDisguises[0] : 0;
            else
                activeDisguiseId.Value = collectedDisguises[0];
            return;
        }

        int currentIndex = -1;
        for (int i = 0; i < count; i++)
        {
            if (collectedDisguises[i] == activeDisguiseId.Value)
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
        {
            activeDisguiseId.Value = collectedDisguises[0];
            return;
        }

        int nextIndex = currentIndex + 1;
        if (nextIndex >= count)
        {
            if (includeNoneInCycle)
                activeDisguiseId.Value = 0;
            else
                activeDisguiseId.Value = collectedDisguises[0];
        }
        else
            activeDisguiseId.Value = collectedDisguises[nextIndex];
    }

    private void CycleDisguiseLocal()
    {
        int count = localCollectedDisguises.Count;
        if (count == 0)
        {
            localActiveDisguiseId = 0;
            OnActiveDisguiseChanged?.Invoke(0);
            return;
        }

        if (count == 1)
        {
            if (includeNoneInCycle)
                localActiveDisguiseId = (localActiveDisguiseId == 0) ? localCollectedDisguises[0] : 0;
            else
                localActiveDisguiseId = localCollectedDisguises[0];

            OnActiveDisguiseChanged?.Invoke(localActiveDisguiseId);
            return;
        }

        int currentIndex = localCollectedDisguises.IndexOf(localActiveDisguiseId);
        if (currentIndex < 0)
        {
            localActiveDisguiseId = localCollectedDisguises[0];
        }
        else
        {
            int nextIndex = currentIndex + 1;
            if (nextIndex >= count)
                localActiveDisguiseId = includeNoneInCycle ? 0 : localCollectedDisguises[0];
            else
                localActiveDisguiseId = localCollectedDisguises[nextIndex];
        }

        OnActiveDisguiseChanged?.Invoke(localActiveDisguiseId);
    }

    #endregion
}