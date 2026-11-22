using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class PhaseObjectiveManager : NetworkBehaviour
{
    public static PhaseObjectiveManager Instance { get; private set; }

    [Header("Configuration")]
    [SerializeField] private PhaseObjectiveData objectiveData;
    [SerializeField] private float returnToLobbyDelay = 10f;

    [Header("Optional Spawn References")]
    [SerializeField] private Transform item1SpawnPoint;
    [SerializeField] private Transform item2SpawnPoint;
    [SerializeField] private Vector3 defaultItem1Position = new Vector3(-10.1f, 14.2f, 50.57f);
    [SerializeField] private Vector3 defaultItem2Position = new Vector3(1.25f, 14.2f, 53f);

    private readonly NetworkVariable<int> targetMoney = new(10000, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isItem1Delivered = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isItem2Delivered = new(false, NetworkVariableReadPermission.Everyone,  NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<FixedString64Bytes> item1Name = new("Pedra Ostro", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<FixedString64Bytes> item2Name = new("Coroa da Inglaterra", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isGameEnded = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public int TargetMoney => targetMoney.Value;
    public bool IsItem1Delivered => isItem1Delivered.Value;
    public bool IsItem2Delivered => isItem2Delivered.Value;
    public string Item1Name => item1Name.Value.ToString();
    public string Item2Name => item2Name.Value.ToString();
    public bool IsGameEnded => isGameEnded.Value;
    public PhaseObjectiveData ObjectiveData => objectiveData;
    public EndGameResultData? CurrentResult { get; private set; }

    public event Action<int> OnTargetMoneyChanged;
    public event Action<bool, bool> OnMandatoryItemsChanged;
    public event Action<EndGameResultData> OnEndGameResult;

    private Coroutine returnToLobbyCoroutine;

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
        isItem1Delivered.Value = false;
        isItem2Delivered.Value = false;

        if (objectiveData != null)
        {
            targetMoney.Value = objectiveData.TargetMoney;
            item1Name.Value = new FixedString64Bytes(objectiveData.MandatoryItem1Name);
            item2Name.Value = new FixedString64Bytes(objectiveData.MandatoryItem2Name);
        }
        else
        {
            targetMoney.Value = 10000;
            item1Name.Value = new FixedString64Bytes("Pedra Ostro");
            item2Name.Value = new FixedString64Bytes("Coroa da Inglaterra");
        }

        EnsureMandatoryItemsSpawned();
    }

    private void EnsureMandatoryItemsSpawned()
    {
        if (!IsServer)
            return;

        TreasureItem[] existing = FindObjectsByType<TreasureItem>(FindObjectsSortMode.None);
        bool hasItem1 = false;
        bool hasItem2 = false;

        string name1 = objectiveData != null ? objectiveData.MandatoryItem1Name : "Pedra Ostro";
        string name2 = objectiveData != null ? objectiveData.MandatoryItem2Name : "Coroa da Inglaterra";

        foreach (var t in existing)
        {
            if (t == null) continue;
            string tName = t.ItemData != null ? t.ItemData.ItemName : t.name;
            if (string.Equals(tName, name1, StringComparison.OrdinalIgnoreCase)) hasItem1 = true;
            if (string.Equals(tName, name2, StringComparison.OrdinalIgnoreCase)) hasItem2 = true;
        }

        GameObject prefab1 = (objectiveData != null && objectiveData.MandatoryItem1 != null) ? objectiveData.MandatoryItem1.ItemPrefab : null;
        if (!hasItem1 && prefab1 != null)
        {
            Vector3 pos = item1SpawnPoint != null ? item1SpawnPoint.position : defaultItem1Position;
            Quaternion rot = item1SpawnPoint != null ? item1SpawnPoint.rotation : Quaternion.identity;
            GameObject instance = Instantiate(prefab1, pos, rot);
            if (instance.TryGetComponent<NetworkObject>(out var netObj))
            {
                netObj.Spawn(destroyWithScene: true);
            }
        }

        GameObject prefab2 = (objectiveData != null && objectiveData.MandatoryItem2 != null) ? objectiveData.MandatoryItem2.ItemPrefab : null;
        if (!hasItem2 && prefab2 != null)
        {
            Vector3 pos = item2SpawnPoint != null ? item2SpawnPoint.position : defaultItem2Position;
            Quaternion rot = item2SpawnPoint != null ? item2SpawnPoint.rotation : Quaternion.identity;
            GameObject instance = Instantiate(prefab2, pos, rot);
            if (instance.TryGetComponent<NetworkObject>(out var netObj))
            {
                netObj.Spawn(destroyWithScene: true);
            }
        }
    }

    public void OnTreasureDeliveredServer(TreasureItem treasure)
    {
        if (!IsServer || treasure == null)
            return;

        string deliveredName = treasure.ItemData != null ? treasure.ItemData.ItemName : treasure.name;

        if (objectiveData != null)
        {
            if (objectiveData.MandatoryItem1 != null && treasure.ItemData == objectiveData.MandatoryItem1)
                isItem1Delivered.Value = true;
            else if (!string.IsNullOrEmpty(objectiveData.MandatoryItem1Name) &&
                     string.Equals(deliveredName, objectiveData.MandatoryItem1Name, StringComparison.OrdinalIgnoreCase))
                isItem1Delivered.Value = true;

            if (objectiveData.MandatoryItem2 != null && treasure.ItemData == objectiveData.MandatoryItem2)
                isItem2Delivered.Value = true;
            else if (!string.IsNullOrEmpty(objectiveData.MandatoryItem2Name) &&
                     string.Equals(deliveredName, objectiveData.MandatoryItem2Name, StringComparison.OrdinalIgnoreCase))
                isItem2Delivered.Value = true;
        }
        else
        {
            if (string.Equals(deliveredName, item1Name.Value.ToString(), StringComparison.OrdinalIgnoreCase))
                isItem1Delivered.Value = true;

            if (string.Equals(deliveredName, item2Name.Value.ToString(), StringComparison.OrdinalIgnoreCase))
                isItem2Delivered.Value = true;
        }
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

    public static EndGameResultData CalculateResult(int totalLoot, int capturedCount, int penaltyPerPlayer, int targetGoal, bool item1Delivered, bool item2Delivered, string item1Name = "Pedra Ostro", string item2Name = "Coroa da Inglaterra", string customDefeatReason = null)
    {
        int totalPenalty = capturedCount * penaltyPerPlayer;
        int finalMoney = totalLoot - totalPenalty;

        bool mandatoryItemsDone = item1Delivered && item2Delivered;
        bool financialGoalMet = finalMoney >= targetGoal;

        bool isVictory;
        string reasonMessage;

        if (!string.IsNullOrEmpty(customDefeatReason))
        {
            isVictory = false;
            reasonMessage = customDefeatReason;
        }
        else
        {
            isVictory = mandatoryItemsDone && financialGoalMet;
            if (isVictory)
            {
                reasonMessage = "Fase concluida com sucesso! Todos os objetivos foram alcancados.";
            }
            else
            {
                if (!mandatoryItemsDone && !financialGoalMet)
                    reasonMessage = "Itens obrigatorios ausentes e meta financeira nao atingida.";
                else if (!mandatoryItemsDone)
                    reasonMessage = "Os dois itens obrigatorios da fase nao foram coletados.";
                else
                    reasonMessage = "A meta financeira nao foi atingida apos os descontos por captura.";
            }
        }

        return new EndGameResultData
        {
            isVictory = isVictory,
            totalLoot = totalLoot,
            capturedCount = capturedCount,
            penaltyAmount = totalPenalty,
            finalMoney = finalMoney,
            targetMoney = targetGoal,
            item1Collected = item1Delivered,
            item2Collected = item2Delivered,
            item1Name = new FixedString64Bytes(item1Name ?? "Pedra Ostro"),
            item2Name = new FixedString64Bytes(item2Name ?? "Coroa da Inglaterra"),
            reasonMessage = new FixedString128Bytes(reasonMessage)
        };
    }

    public bool TryTriggerExtractionServer(ulong requesterClientId = ulong.MaxValue)
    {
        if (!IsServer || isGameEnded.Value)
            return false;

        int totalLoot = LootValueManager.Instance != null ? LootValueManager.Instance.TotalLootValue : 0;
        int capturedCount = GetCapturedActivePlayersCountServer();
        int penaltyPerPlayer = objectiveData != null ? objectiveData.PenaltyPerCapturedPlayer : 1000;
        int goal = targetMoney.Value;

        EndGameResultData result = CalculateResult(totalLoot, capturedCount, penaltyPerPlayer, goal, isItem1Delivered.Value, isItem2Delivered.Value, item1Name.Value.ToString(), item2Name.Value.ToString());

        if (!result.isVictory)
        {
            if (requesterClientId != ulong.MaxValue)
                NotifyExtractionFailedClientRpc(requesterClientId, result.reasonMessage.ToString());

            return false;
        }

        EndGameServer(result);
        return true;
    }

    [ClientRpc]
    private void NotifyExtractionFailedClientRpc(ulong targetClientId, string message)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == targetClientId)
        {
            if (LootUI.Instance != null)
                LootUI.Instance.ShowNotification(message);
        }
    }

    public void TriggerDefeatServer(string rawReason)
    {
        if (!IsServer || isGameEnded.Value)
            return;

        int totalLoot = LootValueManager.Instance != null ? LootValueManager.Instance.TotalLootValue : 0;
        int capturedCount = GetCapturedActivePlayersCountServer();
        int penaltyPerPlayer = objectiveData != null ? objectiveData.PenaltyPerCapturedPlayer : 1000;
        int goal = targetMoney.Value;

        string localizedReason;
        if (string.IsNullOrEmpty(rawReason))
            localizedReason = "A equipe foi derrotada.";
        
        else if (rawReason.Contains("phase timer expired", StringComparison.OrdinalIgnoreCase) || rawReason.Contains("tempo", StringComparison.OrdinalIgnoreCase))
            localizedReason = "O tempo de fuga acabou!";
        
        else if (rawReason.Contains("imprisoned", StringComparison.OrdinalIgnoreCase) || rawReason.Contains("capturad", StringComparison.OrdinalIgnoreCase))
            localizedReason = "Toda a equipe foi capturada pelos guardas!";
        
        else
            localizedReason = rawReason;

        EndGameResultData result = CalculateResult(totalLoot, capturedCount, penaltyPerPlayer, goal, isItem1Delivered.Value, isItem2Delivered.Value, item1Name.Value.ToString(), item2Name.Value.ToString(), localizedReason);
        EndGameServer(result);
    }

    private void EndGameServer(EndGameResultData result)
    {
        if (!IsServer || isGameEnded.Value)
            return;

        isGameEnded.Value = true;
        ShowEndGameResultClientRpc(result);

        if (returnToLobbyCoroutine != null)
            StopCoroutine(returnToLobbyCoroutine);

        returnToLobbyCoroutine = StartCoroutine(ReturnToLobbyRoutine());
    }

    [ClientRpc]
    private void ShowEndGameResultClientRpc(EndGameResultData resultData)
    {
        CurrentResult = resultData;
        EndGameResultUI resultUI = EndGameResultUI.Instance;
        if (resultUI == null)
            resultUI = FindFirstObjectByType<EndGameResultUI>(FindObjectsInactive.Include);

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