using Unity.Netcode;
using UnityEngine;

public class PhaseTransitionButton : NetworkBehaviour
{
    [Header("Transition Settings")]
    [SerializeField] private SceneData targetSceneData;
    [SerializeField] private bool canTriggerMultipleTimes = false;

    private HoldInteractable holdInteractable;
    private bool hasTriggered = false;

    private void Awake()
    {
        holdInteractable = GetComponent<HoldInteractable>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.AddListener(HandleHoldCompleted);
    }

    public override void OnNetworkDespawn()
    {
        if (holdInteractable != null)
            holdInteractable.OnHoldCompleted.RemoveListener(HandleHoldCompleted);

        base.OnNetworkDespawn();
    }

    private void HandleHoldCompleted(GameObject interactor)
    {
        if (hasTriggered && !canTriggerMultipleTimes)
            return;

        if (IsServer)
            TriggerSceneLoad();
        else
            RequestTransitionServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTransitionServerRpc(RpcParams rpcParams = default)
    {
        if (hasTriggered && !canTriggerMultipleTimes)
            return;

        TriggerSceneLoad();
    }

    private void TriggerSceneLoad()
    {
        if (hasTriggered && !canTriggerMultipleTimes)
            return;

        if (targetSceneData == null)
            return;

        if (string.IsNullOrEmpty(targetSceneData.SceneName))
            return;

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
        }
    }
}