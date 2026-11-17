using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Enemy))]
public class NpcDialogue : NetworkBehaviour, IInteractable
{
    private const ulong NoTalker = ulong.MaxValue;

    [SerializeField] private string promptMessage = "Talk";
    [SerializeField] private NpcDialogueInfo info;

    [Header("Talk (server)")]
    [Tooltip("Graus/s que o NPC gira para olhar o Infiltrado.")]
    [SerializeField, Min(1f)] private float turnSpeed = 360f;
    [Tooltip("Distância XZ máxima para começar e manter a conversa.")]
    [SerializeField, Min(0.5f)] private float maxTalkDistance = 5f;
    [Tooltip("Segundos até o server encerrar sozinho (cliente caiu sem fechar).")]
    [SerializeField, Min(1f)] private float maxTalkDuration = 60f;

    private static bool hasLoggedMissingDialogueUI;

    private Enemy enemy;
    private readonly NpcDialogueSequence sequence = new NpcDialogueSequence();
    private ulong serverTalkerClientId = NoTalker;
    private bool isLocalDialogueOpen;
    private bool localSawTalk;

    public float TurnSpeed => turnSpeed;
    public float MaxTalkDistance => maxTalkDistance;
    public float MaxTalkDuration => maxTalkDuration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasLoggedMissingDialogueUI = false;
    }

    #region Lifecycle

    private void Awake()
    {
        enemy = GetComponent<Enemy>();

        if (enemy.Kind != EnemyKind.Character)
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' is a {enemy.Kind}. Only {EnemyKind.Character} NPCs can talk; remove this component.");

        if (info == null)
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' has no {nameof(NpcDialogueInfo)} assigned.");
        else if (!info.HasAnyLine)
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}': '{info.name}' has no crucial or common lines.");
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        enemy.OnStateChanged += HandleStateChanged;
    }

    public override void OnNetworkDespawn()
    {
        enemy.OnStateChanged -= HandleStateChanged;
        CloseLocalDialogue();
        base.OnNetworkDespawn();
    }

    #endregion
    #region IInteractable

    public string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy || !IsSpawned)
            return false;

        if (info == null || !info.HasAnyLine)
            return false;

        if (enemy.Kind != EnemyKind.Character || enemy.IsDisabled)
            return false;

        EnemyState state = enemy.CurrentState;
        if (state != EnemyState.Patrol && state != EnemyState.Investigate)
            return false;

        if (!PlayerInfiltrator.IsInfiltrator(interactor))
            return false;

        DialogueUI dialogueUI = DialogueUI.Instance;
        if (dialogueUI == null)
        {
            if (!hasLoggedMissingDialogueUI)
            {
                Debug.LogError($"[{nameof(NpcDialogue)}] No {nameof(DialogueUI)} in the scene. Drop the DialogueUI prefab inside the HUD Canvas.");
                hasLoggedMissingDialogueUI = true;
            }

            return false;
        }

        return dialogueUI.CanOpen;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (!interactor.TryGetComponent(out NetworkObject interactorNetObj))
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}': interactor '{interactor.name}' has no {nameof(NetworkObject)}.");
            return;
        }

        int disguiseId = 0;
        if (interactor.TryGetComponent(out PlayerInfiltrator infiltrator))
        {
            disguiseId = infiltrator.ActiveDisguiseId;
        }

        if (!sequence.TryNext(info, disguiseId, out string line))
            return;

        DialogueUI dialogueUI = DialogueUI.Instance;
        isLocalDialogueOpen = true;
        localSawTalk = false;
        dialogueUI.Open(this, info.NpcName, line);

        if (dialogueUI.ActiveSpeaker != this)
        {
            isLocalDialogueOpen = false;
            sequence.UndoLast();
            return;
        }

        RequestTalkRpc(interactorNetObj);
    }

    #endregion
    #region Client

    /// <summary>Chamado pelo <see cref="DialogueUI"/> em qualquer fechamento.</summary>
    public void OnLocalDialogueClosed()
    {
        if (!isLocalDialogueOpen)
            return;

        isLocalDialogueOpen = false;
        localSawTalk = false;

        if (IsSpawned)
            EndTalkRpc();
    }

    private void HandleStateChanged(EnemyState previous, EnemyState current)
    {
        if (!isLocalDialogueOpen)
            return;

        if (current == EnemyState.Talk)
        {
            localSawTalk = true;
            sequence.ConfirmLast();
            return;
        }

        if (localSawTalk)
            CloseLocalDialogue();
    }

    private void CloseLocalDialogue()
    {
        if (!isLocalDialogueOpen)
            return;

        DialogueUI dialogueUI = DialogueUI.Instance;
        if (dialogueUI != null && dialogueUI.ActiveSpeaker == this)
            dialogueUI.Close();
        else
            OnLocalDialogueClosed();
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void TalkDeniedRpc(RpcParams rpcParams)
    {
        if (!localSawTalk)
            sequence.UndoLast();

        CloseLocalDialogue();
    }

    #endregion
    #region Server

    public void ServerSetTalker(ulong clientId)
    {
        serverTalkerClientId = clientId;
    }

    public void ServerClearTalker()
    {
        serverTalkerClientId = NoTalker;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTalkRpc(NetworkObjectReference interactorRef, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        if (!CanStartTalkServer(interactorRef, senderId))
        {
            TalkDeniedRpc(RpcTarget.Single(senderId, RpcTargetUse.Temp));
            return;
        }

        enemy.ChangeState(EnemyState.Talk, senderId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void EndTalkRpc(RpcParams rpcParams = default)
    {
        if (serverTalkerClientId != rpcParams.Receive.SenderClientId || enemy.CurrentState != EnemyState.Talk)
            return;

        enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
    }

    private bool CanStartTalkServer(NetworkObjectReference interactorRef, ulong senderId)
    {
        if (serverTalkerClientId != NoTalker || enemy.IsDisabled)
            return false;

        EnemyState state = enemy.CurrentState;
        if (state != EnemyState.Patrol && state != EnemyState.Investigate)
            return false;

        if (!interactorRef.TryGet(out NetworkObject interactorNetObj))
            return false;

        GameObject interactor = interactorNetObj.gameObject;
        if (!PlayerInfiltrator.IsInfiltrator(interactor))
            return false;

        if (!interactor.TryGetComponent(out PlayerNetworkController networkController) ||
            networkController.ControllingClientId != senderId)
            return false;

        Vector3 delta = interactor.transform.position - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= maxTalkDistance * maxTalkDistance;
    }

    #endregion
}
