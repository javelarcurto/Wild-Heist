using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class VanExtractionZone : NetworkBehaviour, IHoldInteractable
{
    #region Settings & Lifecycle

    [Header("Interaction Settings")]
    [SerializeField] private float holdDuration = 1.5f;
    [SerializeField] private string promptMessage = "";
    [SerializeField] private bool isInteractable = true;

    [Header("Extraction Bounds")]
    [SerializeField] private float extractionRadius = 15f;

    private readonly HashSet<ulong> playersInZone = new HashSet<ulong>();
    private Collider zoneCollider;

    public float HoldDuration => holdDuration;

    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    private void Awake()
    {
        zoneCollider = GetComponent<Collider>();
        if (zoneCollider != null)
            zoneCollider.isTrigger = true;
    }

    #endregion
    #region Zone Triggers

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer)
            return;

        if (TryGetPlayerClientId(other.gameObject, out ulong clientId))
            playersInZone.Add(clientId);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsServer)
            return;

        if (TryGetPlayerClientId(other.gameObject, out ulong clientId))
            playersInZone.Remove(clientId);
    }

    private static bool TryGetPlayerClientId(GameObject obj, out ulong clientId)
    {
        clientId = ulong.MaxValue;
        if (obj == null)
            return false;

        PlayerController pc = obj.GetComponentInParent<PlayerController>() ?? obj.GetComponent<PlayerController>();
        if (pc != null && pc.TryGetComponent<NetworkObject>(out var netObj))
        {
            clientId = netObj.OwnerClientId;
            return true;
        }

        return false;
    }

    #endregion
    #region IHoldInteractable Implementation

    public string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!isInteractable || !enabled || !gameObject.activeInHierarchy)
            return false;

        if (PhaseObjectiveManager.Instance != null && PhaseObjectiveManager.Instance.IsGameEnded)
            return false;

        if (interactor == null)
            return false;

        if (interactor.TryGetComponent<PlayerController>(out var pc) && pc.IsImprisoned)
            return false;

        return true;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (IsServer)
            TryExtractServer(NetworkManager.ServerClientId);
        
        else
            RequestExtractionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestExtractionServerRpc(RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        TryExtractServer(senderClientId);
    }

    private void TryExtractServer(ulong requesterClientId)
    {
        if (PhaseObjectiveManager.Instance == null)
            return;

        if (PhaseObjectiveManager.Instance.IsGameEnded)
            return;

        List<PlayerController> freePlayers = PhaseObjectiveManager.Instance.GetFreeActivePlayersServer();
        if (freePlayers.Count == 0)
        {
            PhaseObjectiveManager.Instance.TriggerDefeatServer("Toda a equipe foi capturada pelos guardas!");
            return;
        }

        int readyCount = 0;
        foreach (var player in freePlayers)
        {
            if (player == null)
                continue;

            bool inZoneByTrigger = player.TryGetComponent<NetworkObject>(out var netObj) && playersInZone.Contains(netObj.OwnerClientId);
            float distToVan = Vector3.Distance(player.transform.position, transform.position);
            bool inZoneByDistance = distToVan <= extractionRadius;

            if (inZoneByTrigger || inZoneByDistance)
                readyCount++;
        }

        if (readyCount >= freePlayers.Count)
            PhaseObjectiveManager.Instance.TryTriggerExtractionServer();
        
        else
            NotifyWaitingForTeamClientRpc(requesterClientId, readyCount, freePlayers.Count);
    }

    [ClientRpc]
    private void NotifyWaitingForTeamClientRpc(ulong targetClientId, int readyCount, int totalFreeCount)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == targetClientId)
        {
            string message = $"Aguardando equipe na Van ({readyCount}/{totalFreeCount})";
            if (LootUI.Instance != null)
                LootUI.Instance.ShowNotification(message);
            else
                Debug.Log($"[{nameof(VanExtractionZone)}] {message}");
        }
    }

    #endregion
}