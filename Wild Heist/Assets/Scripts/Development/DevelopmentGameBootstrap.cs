using System.Collections;
using Unity.Netcode;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class DevelopmentGameBootstrap : MonoBehaviour
{
    #region References & Settings

    public enum TestCharacter
    {
        Anteater = 0,
        Jaguar   = 1,
        Opossum  = 2,
        Parrot   = 3
    }

    [Header("Test Mode")]
    [SerializeField] private bool enableTestMode = false;
    [SerializeField] private TestCharacter character = TestCharacter.Anteater;
    [SerializeField] private string playerName = "Test Player";

    [Header("Spawn Settings")]
    [SerializeField] private Transform customSpawnPoint;
    [SerializeField] [Range(1, 10)] private int framesBeforeStartHost = 2;
    [SerializeField] [Range(1f, 10f)] private float listenTimeoutSeconds = 5f;

    [Header("UI Overrides")]
    [SerializeField] private GameObject characterSetupPanel;

    public bool EnableTestMode => enableTestMode;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (!enableTestMode)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            return;

        SuppressCharacterSetup();
    }

    private void Start()
    {
        if (!enableTestMode)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            return;

        SuppressCharacterSetup();
        StartCoroutine(TestModeBootstrapCoroutine());
    }

    #endregion
    #region Bootstrap Coroutine

    private IEnumerator TestModeBootstrapCoroutine()
    {
        SuppressCharacterSetup();

        for (int i = 0; i < framesBeforeStartHost; i++)
            yield return null;

        SuppressCharacterSetup();

        NetworkManager netMgr = NetworkManager.Singleton;

        if (netMgr == null)
            netMgr = FindFirstObjectByType<NetworkManager>(FindObjectsInactive.Include);

        if (netMgr == null)
            yield break;

        if (!netMgr.gameObject.activeSelf)
            netMgr.gameObject.SetActive(true);

        if (netMgr.IsListening)
            yield break;

        bool started = netMgr.StartHost();

        if (!started)
            yield break;

        float elapsed = 0f;
        while (!netMgr.IsListening)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= listenTimeoutSeconds)
                yield break;
            
            yield return null;
        }

        SuppressCharacterSetup();

        if (PlayerSpawnManager.Instance == null)
            yield break;

        ulong localClientId  = netMgr.LocalClientId;
        int   characterId    = (int)character;
        string resolvedName  = string.IsNullOrWhiteSpace(playerName) ? "Test Player" : playerName;

        GameObject testPrefab = PlayerSpawnManager.Instance.GetPrefabForCharacterId(characterId);
        if (testPrefab == null)
            yield break;

        PlayerSpawnManager.Instance.SpawnOrRepositionPlayer(localClientId, characterId, resolvedName);

        elapsed = 0f;
        NetworkObject playerNetObj = null;

        while (playerNetObj == null || !playerNetObj.IsSpawned)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= listenTimeoutSeconds)
                yield break;

            if (netMgr.ConnectedClients.TryGetValue(localClientId, out var client))
                playerNetObj = client.PlayerObject;

            yield return null;
        }

        if (customSpawnPoint != null && playerNetObj.TryGetComponent<PlayerController>(out var pc))
            pc.TeleportClientRpc(customSpawnPoint.position, customSpawnPoint.rotation);
    }

    #endregion
    #region UI Helpers

    private void SuppressCharacterSetup()
    {
        if (characterSetupPanel != null && characterSetupPanel.activeSelf)
            characterSetupPanel.SetActive(false);

        if (SessionSetupController.Instance != null)
        {
            SessionSetupController.Instance.HideSessionSetup();
            SessionSetupController.Instance.enabled = false;
        }
    }

    #endregion
}