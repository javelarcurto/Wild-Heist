using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class VanExtractionZone : NetworkBehaviour, IHoldInteractable
{
    #region Settings & Lifecycle

    [Header("Interaction Settings")]
    [SerializeField] private float holdDuration = 1.5f;
    [SerializeField] private string promptMessage = "";
    [SerializeField] private bool isInteractable = true;

    [Header("Extraction Bounds")]
    [SerializeField] private float extractionRadius = 5f;

    public float HoldDuration => holdDuration;

    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    private void Awake()
    {
        MeshCollider[] meshColliders = GetComponents<MeshCollider>();
        foreach (var mc in meshColliders)
        {
            if (!mc.convex && mc.isTrigger)
                mc.isTrigger = false;
        }

        if (GetComponent<Collider>() == null && GetComponentInChildren<Collider>() == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(3f, 2.5f, 6f);
            box.center = new Vector3(0f, 1.25f, 0f);
            box.isTrigger = false;
        }
    }

    #endregion
    #region IHoldInteractable Implementation

    public string GetInteractionPrompt()
    {
        return string.IsNullOrEmpty(promptMessage) ? "Segure para escapar" : promptMessage;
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

        if (!AreAllObjectivesMet())
            return false;

        return true;
    }

    private bool AreAllObjectivesMet()
    {
        if (PhaseObjectiveManager.Instance == null)
            return false;

        if (!PhaseObjectiveManager.Instance.IsItem1Delivered)
            return false;

        if (!PhaseObjectiveManager.Instance.IsItem2Delivered)
            return false;

        int totalLoot = LootValueManager.Instance != null ? LootValueManager.Instance.TotalLootValue : 0;
        int capturedCount = 0;
        int penaltyPerPlayer = 1000;

        if (PhaseObjectiveManager.Instance.ObjectiveData != null)
            penaltyPerPlayer = PhaseObjectiveManager.Instance.ObjectiveData.PenaltyPerCapturedPlayer;

        if (AvailableCharacterManager.Instance != null)
            capturedCount = AvailableCharacterManager.Instance.GetImprisonedCharactersCount();

        int finalMoney = totalLoot - (capturedCount * penaltyPerPlayer);

        if (finalMoney < PhaseObjectiveManager.Instance.TargetMoney)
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

            float distToVan = Vector3.Distance(player.transform.position, transform.position);
            if (distToVan <= extractionRadius)
                readyCount++;
        }

        if (readyCount >= freePlayers.Count)
            PhaseObjectiveManager.Instance.TryTriggerExtractionServer(requesterClientId);
        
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