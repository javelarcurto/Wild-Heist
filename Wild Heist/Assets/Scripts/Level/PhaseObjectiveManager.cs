using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PhaseObjectiveManager : NetworkBehaviour
{
    public static PhaseObjectiveManager Instance { get; private set; }

    [Header("Configuration")]
    [SerializeField] private PhaseObjectiveData objectiveData;
    [SerializeField] private float returnToLobbyDelay = 10f;

    [Header("Scene References")]
    [SerializeField] private EndGameResultUI endGameResultUI;

    [Header("Optional Spawn References")]
    [SerializeField] private Transform item1SpawnPoint;
    [SerializeField] private Transform item2SpawnPoint;
    [SerializeField] private Vector3 defaultItem1Position = new Vector3(-10.1f, 14.2f, 50.57f);
    [SerializeField] private Vector3 defaultItem2Position = new Vector3(1.25f, 14.2f, 53f);

    private readonly NetworkVariable<int> targetMoney = new(10000, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isItem1Delivered = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isItem2Delivered = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isGameEnded = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public int TargetMoney => targetMoney.Value;
    public bool IsItem1Delivered => isItem1Delivered.Value;
    public bool IsItem2Delivered => isItem2Delivered.Value;
    public bool IsGameEnded => isGameEnded.Value;
    public PhaseObjectiveData ObjectiveData => objectiveData;
    public EndGameResultData? CurrentResult { get; private set; }

    public event Action<int> OnTargetMoneyChanged;
    public event Action<bool, bool> OnMandatoryItemsChanged;
    public event Action<EndGameResultData> OnEndGameResult;

    private Coroutine returnToLobbyCoroutine;
    private bool hasAwardedPhaseLoot = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        targetMoney.OnValueChanged += HandleTargetMoneyChanged;
        isItem1Delivered.OnValueChanged += HandleItemsChanged;
        isItem2Delivered.OnValueChanged += HandleItemsChanged;

        if (IsServer)
            InitializeServer();

        OnTargetMoneyChanged?.Invoke(targetMoney.Value);
        OnMandatoryItemsChanged?.Invoke(isItem1Delivered.Value, isItem2Delivered.Value);
    }

    public override void OnNetworkDespawn()
    {
        targetMoney.OnValueChanged -= HandleTargetMoneyChanged;
        isItem1Delivered.OnValueChanged -= HandleItemsChanged;
        isItem2Delivered.OnValueChanged -= HandleItemsChanged;

        base.OnNetworkDespawn();
    }

    private void HandleTargetMoneyChanged(int previous, int current)
    {
        OnTargetMoneyChanged?.Invoke(current);
    }

    private void HandleItemsChanged(bool previous, bool current)
    {
        OnMandatoryItemsChanged?.Invoke(isItem1Delivered.Value, isItem2Delivered.Value);
    }

    #region Server Initialization & Management

    public void SetObjectiveData(PhaseObjectiveData data)
    {
        objectiveData = data;
        if (IsServer)
            InitializeServer();
    }

    private void InitializeServer()
    {
        if (!IsServer)
            return;

        isGameEnded.Value = false;
        hasAwardedPhaseLoot = false;
        isItem1Delivered.Value = false;
        isItem2Delivered.Value = false;

        targetMoney.Value = objectiveData != null ? objectiveData.TargetMoney : 10000;

        EnsureMandatoryItemsSpawned();
    }

    private void EnsureMandatoryItemsSpawned()
    {
        if (!IsServer)
            return;

        TreasureItem[] existing = FindObjectsByType<TreasureItem>(FindObjectsSortMode.None);
        bool hasItem1 = false;
        bool hasItem2 = false;

        TreasureItemData data1 = objectiveData != null ? objectiveData.MandatoryItem1 : null;
        TreasureItemData data2 = objectiveData != null ? objectiveData.MandatoryItem2 : null;
        string name1 = objectiveData != null ? objectiveData.MandatoryItem1Name : null;
        string name2 = objectiveData != null ? objectiveData.MandatoryItem2Name : null;

        foreach (var t in existing)
        {
            if (t == null) continue;

            if (data1 != null && t.ItemData == data1)
                hasItem1 = true;
            else if (!hasItem1 && !string.IsNullOrEmpty(name1) && t.ItemData != null &&
                     string.Equals(t.ItemData.ItemName, name1, StringComparison.OrdinalIgnoreCase))
                hasItem1 = true;

            if (data2 != null && t.ItemData == data2)
                hasItem2 = true;
            else if (!hasItem2 && !string.IsNullOrEmpty(name2) && t.ItemData != null &&
                     string.Equals(t.ItemData.ItemName, name2, StringComparison.OrdinalIgnoreCase))
                hasItem2 = true;
        }

        if (!hasItem1 && data1 != null && data1.ItemPrefab != null)
        {
            Vector3 pos = item1SpawnPoint != null ? item1SpawnPoint.position : defaultItem1Position;
            Quaternion rot = item1SpawnPoint != null ? item1SpawnPoint.rotation : Quaternion.identity;
            GameObject instance = Instantiate(data1.ItemPrefab, pos, rot);
            if (instance.TryGetComponent<NetworkObject>(out var netObj))
                netObj.Spawn(destroyWithScene: true);
        }

        if (!hasItem2 && data2 != null && data2.ItemPrefab != null)
        {
            Vector3 pos = item2SpawnPoint != null ? item2SpawnPoint.position : defaultItem2Position;
            Quaternion rot = item2SpawnPoint != null ? item2SpawnPoint.rotation : Quaternion.identity;
            GameObject instance = Instantiate(data2.ItemPrefab, pos, rot);
            if (instance.TryGetComponent<NetworkObject>(out var netObj))
                netObj.Spawn(destroyWithScene: true);
        }
    }

    public void OnTreasureDeliveredServer(TreasureItem treasure)
    {
        if (!IsServer || treasure == null || objectiveData == null)
            return;

        if (objectiveData.MandatoryItem1 != null && treasure.ItemData == objectiveData.MandatoryItem1)
            isItem1Delivered.Value = true;
        else if (treasure.ItemData != null && !string.IsNullOrEmpty(objectiveData.MandatoryItem1Name) &&
                 string.Equals(treasure.ItemData.ItemName, objectiveData.MandatoryItem1Name, StringComparison.OrdinalIgnoreCase))
            isItem1Delivered.Value = true;

        if (objectiveData.MandatoryItem2 != null && treasure.ItemData == objectiveData.MandatoryItem2)
            isItem2Delivered.Value = true;
        else if (treasure.ItemData != null && !string.IsNullOrEmpty(objectiveData.MandatoryItem2Name) &&
                 string.Equals(treasure.ItemData.ItemName, objectiveData.MandatoryItem2Name, StringComparison.OrdinalIgnoreCase))
            isItem2Delivered.Value = true;
    }

    public void SetTargetMoneyServer(int amount)
    {
        if (!IsServer) return;
        targetMoney.Value = Mathf.Max(0, amount);
    }

    public void SetItemDeliveredStateServer(bool item1, bool item2)
    {
        if (!IsServer) return;
        isItem1Delivered.Value = item1;
        isItem2Delivered.Value = item2;
    }

    #endregion

    #region Player & Capture Queries

    public int GetCapturedActivePlayersCountServer()
    {
        if (!IsServer)
            return 0;

        if (AvailableCharacterManager.Instance != null)
            return AvailableCharacterManager.Instance.GetImprisonedCharactersCount();

        int captured = 0;
        PlayerController[] allPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (var pc in allPlayers)
        {
            if (pc != null && pc.IsImprisoned)
                captured++;
        }

        return captured;
    }

    public int GetActivePlayersCountServer()
    {
        if (!IsServer)
            return 0;

        int count = 0;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients != null)
        {
            foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
            {
                var client = kvp.Value;
                if (client != null && client.PlayerObject != null && client.PlayerObject.IsSpawned)
                    count++;
            }
        }

        return count;
    }

    public bool AreAllActivePlayersImprisonedServer()
    {
        if (!IsServer)
            return false;

        if (AvailableCharacterManager.Instance != null)
            return AvailableCharacterManager.Instance.AreAllCharactersImprisoned();

        PlayerController[] allPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        if (allPlayers == null || allPlayers.Length < 4)
            return false;

        int captured = 0;
        foreach (var pc in allPlayers)
        {
            if (pc != null && pc.IsImprisoned)
                captured++;
        }

        return captured >= 4;
    }

    public List<PlayerController> GetFreeActivePlayersServer()
    {
        List<PlayerController> freePlayers = new List<PlayerController>();
        if (!IsServer || NetworkManager.Singleton == null || NetworkManager.Singleton.ConnectedClients == null)
            return freePlayers;

        foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
        {
            var client = kvp.Value;
            if (client != null && client.PlayerObject != null && client.PlayerObject.IsSpawned)
            {
                if (client.PlayerObject.TryGetComponent<PlayerController>(out var pc) && !pc.IsImprisoned)
                {
                    freePlayers.Add(pc);
                }
            }
        }

        return freePlayers;
    }

    #endregion
    #region Victory & Defeat Server Evaluation

    public static EndGameResultData CalculateResult(int totalLoot, int targetGoal, bool item1Delivered, bool item2Delivered)
    {
        bool isVictory = item1Delivered && item2Delivered && totalLoot >= targetGoal;
        return new EndGameResultData { isVictory = isVictory };
    }

    public static EndGameResultData CalculateResult(int totalLoot, int capturedCount, int penaltyPerPlayer, int targetGoal, bool item1Delivered, bool item2Delivered)
    {
        return CalculateResult(totalLoot, targetGoal, item1Delivered, item2Delivered);
    }

    public bool TryTriggerExtractionServer(ulong requesterClientId = ulong.MaxValue)
    {
        if (!IsServer || isGameEnded.Value)
            return false;

        int totalLoot = LootValueManager.Instance != null ? LootValueManager.Instance.TotalLootValue : 0;
        int goal = targetMoney.Value;

        EndGameResultData result = CalculateResult(totalLoot, goal, isItem1Delivered.Value, isItem2Delivered.Value);

        if (!result.isVictory)
        {
            if (requesterClientId != ulong.MaxValue)
                NotifyExtractionFailedClientRpc(requesterClientId);

            return false;
        }

        EndGameServer(result);
        return true;
    }

    [ClientRpc]
    private void NotifyExtractionFailedClientRpc(ulong targetClientId)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == targetClientId)
        {
            if (LootUI.Instance != null)
                LootUI.Instance.ShowNotification("Requisitos de extração não atendidos.");
        }
    }

    public void TriggerDefeatServer(string reason)
    {
        if (!IsServer || isGameEnded.Value)
            return;

        if (!string.IsNullOrEmpty(reason))
            Debug.Log($"[{nameof(PhaseObjectiveManager)}] Defeat triggered: {reason}");

        EndGameServer(new EndGameResultData { isVictory = false });
    }

    private void EndGameServer(EndGameResultData result)
    {
        if (!IsServer || isGameEnded.Value)
            return;

        isGameEnded.Value = true;

        if (result.isVictory && !hasAwardedPhaseLoot)
        {
            hasAwardedPhaseLoot = true;

            int totalLoot = LootValueManager.Instance != null ? LootValueManager.Instance.TotalLootValue : 0;
            int capturedCount = GetCapturedActivePlayersCountServer();
            int penaltyPerPlayer = objectiveData != null ? objectiveData.PenaltyPerCapturedPlayer : 1000;
            int netLoot = Mathf.Max(0, totalLoot - (capturedCount * penaltyPerPlayer));

            if (LobbyNetworkController.Instance != null)
                LobbyNetworkController.Instance.AddReservedAmountServer(netLoot);
            else
                LobbyNetworkController.AddFallbackReservedAmount(netLoot);
        }

        ShowEndGameResultClientRpc(result);

        if (returnToLobbyCoroutine != null)
            StopCoroutine(returnToLobbyCoroutine);

        returnToLobbyCoroutine = StartCoroutine(ReturnToLobbyRoutine());
    }

    [ClientRpc]
    private void ShowEndGameResultClientRpc(EndGameResultData resultData)
    {
        CurrentResult = resultData;

        EndGameResultUI resultUI = endGameResultUI != null ? endGameResultUI : EndGameResultUI.Instance;

        if (resultUI != null)
        {
            resultUI.gameObject.SetActive(true);
            resultUI.HandleEndGameResult(resultData);
        }

        OnEndGameResult?.Invoke(resultData);
    }

    private IEnumerator ReturnToLobbyRoutine()
    {
        yield return new WaitForSeconds(returnToLobbyDelay);
        TransitionToLobby();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestImmediateReturnToLobbyRpc(RpcParams rpcParams = default)
    {
        if (!IsServer)
            return;

        if (!isGameEnded.Value)
            return;

        if (returnToLobbyCoroutine != null)
            StopCoroutine(returnToLobbyCoroutine);

        TransitionToLobby();
    }

    private void TransitionToLobby()
    {
        if (!IsServer)
            return;

        string lobbySceneName = "Lobby";
        if (objectiveData != null && objectiveData.ReturnSceneData != null && !string.IsNullOrEmpty(objectiveData.ReturnSceneData.SceneName))
            lobbySceneName = objectiveData.ReturnSceneData.SceneName;

        if (SceneLoaderManager.Instance != null)
        {
            SceneLoaderManager.Instance.LoadNetworkScene(lobbySceneName);
            return;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            NetworkManager.Singleton.SceneManager.LoadScene(lobbySceneName, UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    #endregion
}
