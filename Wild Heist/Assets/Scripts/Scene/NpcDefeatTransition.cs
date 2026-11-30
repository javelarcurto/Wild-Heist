using Unity.Netcode;
using UnityEngine;

public class NpcDefeatTransition : NetworkBehaviour
{
    public static NpcDefeatTransition Instance { get; private set; }

    [Header("Transition Settings")]
    [SerializeField] private SceneData targetSceneData;
    [SerializeField] private bool canTriggerMultipleTimes = false;

    private bool hasTriggered;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError($"[{nameof(NpcDefeatTransition)}] Duplicate instance on '{name}'. Keep one per gameplay scene.");
            return;
        }

        Instance = this;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (Instance == this)
            Instance = null;
    }

    public void TriggerDefeat(string reason = null)
    {
        if (!IsServer)
            return;

        if (hasTriggered && !canTriggerMultipleTimes)
            return;

        if (!string.IsNullOrEmpty(reason))
            Debug.Log($"[{nameof(NpcDefeatTransition)}] Defeat: {reason}");
        else
            Debug.Log($"[{nameof(NpcDefeatTransition)}] Defeat triggered by '{name}'.");

        if (PhaseObjectiveManager.Instance != null)
        {
            hasTriggered = true;
            PhaseObjectiveManager.Instance.TriggerDefeatServer(reason);
            return;
        }

        TriggerSceneLoad();
    }

    private void TriggerSceneLoad()
    {
        if (hasTriggered && !canTriggerMultipleTimes)
            return;

        if (targetSceneData == null)
        {
            Debug.LogError($"[{nameof(NpcDefeatTransition)}] '{name}' has no {nameof(SceneData)} assigned. Assign LobbyData in the Inspector.");
            return;
        }

        if (string.IsNullOrEmpty(targetSceneData.SceneName))
        {
            Debug.LogError($"[{nameof(NpcDefeatTransition)}] '{name}' {nameof(SceneData)} has an empty scene name.");
            return;
        }

        hasTriggered = true;

        string sceneToLoad = targetSceneData.SceneName;

        if (SceneLoaderManager.Instance != null)
        {
            SceneLoaderManager.Instance.LoadNetworkScene(sceneToLoad);
            return;
        }

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.LoadScene(
                sceneToLoad,
                UnityEngine.SceneManagement.LoadSceneMode.Single);
            return;
        }

        Debug.LogError($"[{nameof(NpcDefeatTransition)}] No {nameof(SceneLoaderManager)} or Network SceneManager available to load '{sceneToLoad}'.");
    }
}
