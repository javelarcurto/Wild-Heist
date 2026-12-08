using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using WildHeist.Localization;

[RequireComponent(typeof(Enemy))]
[AddComponentMenu("Wild Heist/NPC/Capabilities/Npc Dialogue")]
public class NpcDialogue : NetworkBehaviour, IInteractable
{
    private const ulong NoTalker = ulong.MaxValue;
    private const int PatienceMax = 3;
    private const string FallbackLine = "...";
    private const string LockedLabel = "Locked";
    private const string SilenceLabel = "Say nothing";
    private const string PissedPrompt = "He's pissed";

    public enum SessionPhase : byte
    {
        Idle = 0,
        Choosing = 1,
        Reply = 2
    }

    private enum ReplyAfter : byte
    {
        None = 0,
        Pissed = 1,
        Break = 2
    }

    private enum ChoiceMode : byte
    {
        Root = 0,
        Tree = 1
    }

    [Serializable]
    public class SpecialGate
    {
        public string optionId;
        public DialogueContextVolume contextVolume;
        public bool requireManualUnlock;
        [NonSerialized] public bool manualUnlocked;
    }

    [Serializable]
    public class DialogueEventBinding
    {
        public string eventId;
        public UnityEvent onFired;
    }

    [SerializeField] private string promptMessage = "Talk";
    [SerializeField] private NpcDialogueInfo info;

    [Tooltip("Optional: all dialogue assets this NPC may use (default + rest/awake). Enables client sync after ServerApplyDialogueInfo.")]
    [SerializeField] private NpcDialogueInfo[] clientDialogueSyncPool;

    [Header("Special Gates")]
    [SerializeField] private SpecialGate[] gates = Array.Empty<SpecialGate>();

    [Header("Dialogue Events")]
    [SerializeField] private DialogueEventBinding[] events = Array.Empty<DialogueEventBinding>();

    [Header("Talk (server)")]
    [SerializeField, Min(1f)] private float turnSpeed = 360f;
    [SerializeField, Min(0.5f)] private float maxTalkDistance = 5f;
    [SerializeField, Min(1f)] private float maxTalkDuration = 60f;
    [SerializeField] private float[] patienceTimeMultiplier = { 1f, 0.8f, 0.6f, 0.45f };

    [Header("Pissed")]
    [Tooltip("Seconds the guard refuses to talk after the dialogue window closes.")]
    [SerializeField, Min(0.5f)] private float pissedDuration = 12f;

    [Header("Events")]
    [SerializeField] private UnityEvent onPatienceBreak;

    private static bool hasLoggedMissingDialogueUI;

    private readonly NetworkVariable<byte> patience = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> attentionRemaining = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> attentionWindow = new(
        1f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<byte> sessionPhase = new(
        (byte)SessionPhase.Idle,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> isPissed = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> pissedSecondsRemaining = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly HashSet<string> lockedOptionIds = new();
    private readonly HashSet<string> manualUnlockedOptionIds = new();

    private Enemy enemy;
    private readonly NpcDialogueSequence sequence = new NpcDialogueSequence();
    private ulong serverTalkerClientId = NoTalker;
    private bool isLocalDialogueOpen;
    private bool localSawTalk;
    private bool localAllowSilence = true;
    private float pissedUntilServerTime;
    private bool pendingRestAfterTalk;
    private bool pendingWakeAfterTalk;

    private ChoiceMode choiceMode = ChoiceMode.Root;
    private ReplyAfter replyAfter = ReplyAfter.None;
    private NpcDialogueTree activeTree;
    private string activeNodeId = string.Empty;
    private string activeBranchingOptionId = string.Empty;

    private string cachedStallLine = string.Empty;
    private string cachedSpecial1Line = LockedLabel;
    private string cachedSpecial2Line = LockedLabel;
    private bool special1Unlocked;
    private bool special2Unlocked;
    private NpcDialogueInfo.StallEntry cachedStallEntry;
    private bool hasCachedStallEntry;
    private NpcDialogueInfo.SpecialOption cachedSpecial1;
    private NpcDialogueInfo.SpecialOption cachedSpecial2;
    private bool hasCachedSpecial1;
    private bool hasCachedSpecial2;
    private string[] cachedTreeLabels = { FallbackLine, FallbackLine, FallbackLine, FallbackLine };
    private byte cachedEnabledMask = 0x0F;

    public float TurnSpeed => turnSpeed;
    public float MaxTalkDistance => maxTalkDistance;
    public float MaxTalkDuration => maxTalkDuration;
    public NpcDialogueInfo DefaultDialogueInfo => info;
    public int Patience => patience.Value;
    public float AttentionRemaining => attentionRemaining.Value;
    public float AttentionWindow => Mathf.Max(0.01f, attentionWindow.Value);
    public float AttentionNormalized => Mathf.Clamp01(attentionRemaining.Value / AttentionWindow);
    public SessionPhase Phase => (SessionPhase)sessionPhase.Value;
    public bool IsPissed => isPissed.Value;
    public float PissedSecondsRemaining => pissedSecondsRemaining.Value;
    public bool AllowsSilence => localAllowSilence;

    /// <summary>Server: swap line pool (e.g. rest vs awake).</summary>
    public void ServerApplyDialogueInfo(NpcDialogueInfo newInfo)
    {
        if (!IsServer || newInfo == null)
            return;

        info = newInfo;

        int syncIndex = ResolveDialogueSyncIndex(newInfo);
        if (syncIndex >= 0)
            SyncDialogueInfoClientRpc(syncIndex);
    }

    public void SetSpecialUnlockedServer(string optionId, bool unlocked)
    {
        if (!IsServer || string.IsNullOrEmpty(optionId))
            return;

        if (unlocked)
            manualUnlockedOptionIds.Add(optionId);
        else
            manualUnlockedOptionIds.Remove(optionId);

        SpecialGate gate = FindGate(optionId);
        if (gate != null)
            gate.manualUnlocked = unlocked;
    }

    public void UnlockOptionServer(string optionId)
    {
        if (!IsServer || string.IsNullOrEmpty(optionId))
            return;

        lockedOptionIds.Remove(optionId);
    }

    public void QueueRestWhenTalkEndsServer()
    {
        if (!IsServer)
            return;

        pendingRestAfterTalk = true;
        pendingWakeAfterTalk = false;
    }

    public void QueueWakeWhenTalkEndsServer()
    {
        if (!IsServer)
            return;

        pendingWakeAfterTalk = true;
        pendingRestAfterTalk = false;
    }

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
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}': '{info.name}' has no dialogue lines.");
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        enemy.OnStateChanged += HandleStateChanged;
        patience.OnValueChanged += HandlePatienceChanged;
        attentionRemaining.OnValueChanged += HandleAttentionChanged;
        sessionPhase.OnValueChanged += HandlePhaseChanged;
        isPissed.OnValueChanged += HandlePissedChanged;
    }

    public override void OnNetworkDespawn()
    {
        enemy.OnStateChanged -= HandleStateChanged;
        patience.OnValueChanged -= HandlePatienceChanged;
        attentionRemaining.OnValueChanged -= HandleAttentionChanged;
        sessionPhase.OnValueChanged -= HandlePhaseChanged;
        isPissed.OnValueChanged -= HandlePissedChanged;
        CloseLocalDialogue();
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (!IsServer || !isPissed.Value)
            return;

        float remaining = pissedUntilServerTime - Time.time;
        if (remaining <= 0f)
        {
            isPissed.Value = false;
            pissedSecondsRemaining.Value = 0f;
            return;
        }

        pissedSecondsRemaining.Value = remaining;
    }

    #endregion
    #region IInteractable

    public string GetInteractionPrompt()
    {
        if (IsPissedForLocalPrompt())
        {
            string pissedPrompt = LocalizationHelper.GetUI("INTERACT_NPC_PISSED", PissedPrompt);
            int seconds = Mathf.CeilToInt(pissedSecondsRemaining.Value);
            if (seconds > 0)
                return $"{pissedPrompt} ({seconds}s)";
            return pissedPrompt;
        }

        return LocalizationHelper.LocalizeInteractionPrompt(promptMessage);
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy || !IsInteractionNetworkReady)
            return false;

        if (info == null || !info.HasAnyLine)
            return false;

        if (enemy.Kind != EnemyKind.Character || enemy.IsDisabled)
            return false;

        EnemyState state = enemy.CurrentState;
        if (state != EnemyState.Patrol && state != EnemyState.Investigate)
            return false;

        return PlayerInfiltrator.IsInfiltrator(interactor);
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        if (IsPissedForLocalPrompt())
            return;

        DialogueUI dialogueUI = DialogueUI.Instance;
        if (dialogueUI == null)
        {
            if (!hasLoggedMissingDialogueUI)
            {
                Debug.LogError($"[{nameof(NpcDialogue)}] No {nameof(DialogueUI)} in the scene. Drop the DialogueUI prefab inside the HUD Canvas.");
                hasLoggedMissingDialogueUI = true;
            }

            return;
        }

        if (!dialogueUI.CanOpen)
            return;

        if (!interactor.TryGetComponent(out NetworkObject interactorNetObj))
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}': interactor '{interactor.name}' has no {nameof(NetworkObject)}.");
            return;
        }

        isLocalDialogueOpen = true;
        localSawTalk = false;
        dialogueUI.OpenWaiting(this);

        if (dialogueUI.ActiveSpeaker != this)
        {
            isLocalDialogueOpen = false;
            return;
        }

        RequestTalkRpc(interactorNetObj);
    }

    #endregion
    #region Client

    public void OnLocalDialogueClosed()
    {
        if (!isLocalDialogueOpen)
            return;

        isLocalDialogueOpen = false;
        localSawTalk = false;

        if (IsSpawned)
            EndTalkRpc();
    }

    public void OnLocalChoseSilence()
    {
        if (!isLocalDialogueOpen || !IsSpawned || !AllowsSilence)
            return;

        ChooseReplyRpc(3);
    }

    public void OnLocalChoseOption(int optionIndex)
    {
        if (!isLocalDialogueOpen || !IsSpawned)
            return;

        if (optionIndex < 0 || optionIndex > 3)
            return;

        ChooseReplyRpc(optionIndex);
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

    private void HandlePatienceChanged(byte previous, byte current)
    {
        if (isLocalDialogueOpen)
            DialogueUI.Instance?.RefreshPatience(current);
    }

    private void HandleAttentionChanged(float previous, float current)
    {
        if (isLocalDialogueOpen)
            DialogueUI.Instance?.RefreshAttention(AttentionNormalized);
    }

    private void HandlePhaseChanged(byte previous, byte current)
    {
        if (!isLocalDialogueOpen)
            return;

        SessionPhase phase = (SessionPhase)current;
        if (phase == SessionPhase.Reply)
            DialogueUI.Instance?.HideChoices();
    }

    private void HandlePissedChanged(bool previous, bool current)
    {
    }

    private void CloseLocalDialogue()
    {
        if (!isLocalDialogueOpen)
            return;

        DialogueUI dialogueUI = DialogueUI.Instance;
        if (dialogueUI != null && dialogueUI.ActiveSpeaker == this)
            dialogueUI.CloseFromSpeaker();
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

    [ClientRpc]
    private void SyncDialogueInfoClientRpc(int poolIndex)
    {
        if (IsServer)
            return;

        if (clientDialogueSyncPool == null || poolIndex < 0 || poolIndex >= clientDialogueSyncPool.Length)
            return;

        NpcDialogueInfo resolved = clientDialogueSyncPool[poolIndex];
        if (resolved == null)
            return;

        info = resolved;
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void ShowChoicesRpc(
        string speakerName,
        string guardLine,
        string label0,
        string label1,
        string label2,
        string label3,
        byte enabledMask,
        byte patienceValue,
        float attentionNorm,
        bool allowSilence,
        RpcParams rpcParams = default)
    {
        DialogueUI dialogueUI = DialogueUI.Instance;
        if (dialogueUI == null)
            return;

        isLocalDialogueOpen = true;
        localAllowSilence = allowSilence;
        dialogueUI.ShowChoices(
            this,
            speakerName,
            guardLine,
            new[] { label0, label1, label2, label3 },
            enabledMask,
            patienceValue,
            attentionNorm,
            allowSilence);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void ShowReplyRpc(string guardLine, RpcParams rpcParams = default)
    {
        localAllowSilence = false;
        DialogueUI.Instance?.ShowReply(guardLine);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void CloseDialogueRpc(RpcParams rpcParams = default)
    {
        if (!isLocalDialogueOpen)
            return;

        isLocalDialogueOpen = false;
        localSawTalk = false;
        DialogueUI.Instance?.CloseFromSpeaker();
    }

    #endregion
    #region Server

    private bool IsInteractionNetworkReady =>
        !IsMultiplayerActive || IsSpawned;

    private static bool IsMultiplayerActive =>
        NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

    private bool IsPissedForLocalPrompt() => isPissed.Value;

    private int ResolveDialogueSyncIndex(NpcDialogueInfo candidate)
    {
        if (clientDialogueSyncPool == null || clientDialogueSyncPool.Length == 0)
            return -1;

        for (int i = 0; i < clientDialogueSyncPool.Length; i++)
        {
            if (clientDialogueSyncPool[i] == candidate)
                return i;
        }

        return -1;
    }

    public void ServerSetTalker(ulong clientId)
    {
        serverTalkerClientId = clientId;
        ServerBeginSession();
    }

    public void ServerClearTalker()
    {
        serverTalkerClientId = NoTalker;
        sessionPhase.Value = (byte)SessionPhase.Idle;
        attentionRemaining.Value = 0f;
        ClearTreeState();
        ApplyPendingRestWake();
    }

    /// <summary>Server: called from TalkStateHandler each tick.</summary>
    public void ServerTickSession(float deltaTime)
    {
        if (!IsServer)
            return;

        if (isPissed.Value && Time.time >= pissedUntilServerTime)
        {
            isPissed.Value = false;
            pissedSecondsRemaining.Value = 0f;
        }

        if (serverTalkerClientId == NoTalker)
            return;

        SessionPhase phase = (SessionPhase)sessionPhase.Value;
        if (phase == SessionPhase.Choosing || phase == SessionPhase.Reply)
        {
            attentionRemaining.Value = Mathf.Max(0f, attentionRemaining.Value - deltaTime);
            if (attentionRemaining.Value > 0f)
                return;

            if (phase == SessionPhase.Choosing)
                ServerChooseSilence();
            else
                ServerFinishReply();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTalkRpc(NetworkObjectReference interactorRef, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        if (isPissed.Value || !CanStartTalkServer(interactorRef, senderId))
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

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ChooseReplyRpc(int optionIndex, RpcParams rpcParams = default)
    {
        if (serverTalkerClientId != rpcParams.Receive.SenderClientId || enemy.CurrentState != EnemyState.Talk)
            return;

        if ((SessionPhase)sessionPhase.Value != SessionPhase.Choosing)
            return;

        if (choiceMode == ChoiceMode.Tree)
        {
            ServerChooseTreeOption(optionIndex);
            return;
        }

        if (optionIndex == 3)
        {
            ServerChooseSilence();
            return;
        }

        if (optionIndex == 0)
        {
            ServerChooseStall();
            return;
        }

        if (optionIndex == 1 || optionIndex == 2)
            ServerChooseSpecial(optionIndex);
    }

    private void ServerBeginSession()
    {
        if (!IsServer || info == null)
            return;

        ClearTreeState();
        choiceMode = ChoiceMode.Root;
        sessionPhase.Value = (byte)SessionPhase.Choosing;
        RebuildRootChoiceCache(TryGetTalkerPlayer(out PlayerDisguise disguise) ? disguise : null);

        TimedLinePick opening = PickOpeningLine();
        SetAttentionWindow(opening.seconds * ResolvePatienceMultiplier());
        SendChoicesToTalker(opening.text);
    }

    private void ServerChooseStall()
    {
        if (!hasCachedStallEntry)
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' has no stall entries for patience {patience.Value}.");
            ServerChooseSilence();
            return;
        }

        NpcDialogueInfo.StallEntry entry = cachedStallEntry;
        int delta = entry.patienceDelta == 0 ? 1 : entry.patienceDelta;
        if (ServerApplyPatienceDelta(delta))
            return;

        string reply = string.IsNullOrEmpty(entry.guardReply) ? FallbackLine : entry.guardReply;
        float seconds = entry.replySeconds > 0f ? entry.replySeconds : 1.5f;
        ServerEnterReply(reply, seconds, ReplyAfter.None);
    }

    private void ServerChooseSpecial(int optionIndex)
    {
        bool unlocked = optionIndex == 1 ? special1Unlocked : special2Unlocked;
        bool hasOption = optionIndex == 1 ? hasCachedSpecial1 : hasCachedSpecial2;
        if (!unlocked || !hasOption)
            return;

        NpcDialogueInfo.SpecialOption special = optionIndex == 1 ? cachedSpecial1 : cachedSpecial2;
        if (special.mode == NpcDialogueInfo.SpecialMode.Branching)
        {
            ServerEnterTree(special);
            return;
        }

        if (ServerApplyPatienceDelta(special.patienceDelta))
            return;

        FireEvent(special.eventId);

        if (special.lockAfterUse && !string.IsNullOrEmpty(special.optionId))
            lockedOptionIds.Add(special.optionId);

        string reply = string.IsNullOrEmpty(special.guardReply) ? FallbackLine : special.guardReply;
        float seconds = special.replySeconds > 0f ? special.replySeconds : 1.5f;
        ServerEnterReply(reply, seconds, ReplyAfter.None);
    }

    private void ServerEnterTree(NpcDialogueInfo.SpecialOption special)
    {
        if (special.tree == null)
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' branching option '{special.optionId}' has no tree.");
            return;
        }

        if (!special.tree.TryGetEntryNode(out NpcDialogueTree.TreeNode entry))
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' tree '{special.tree.name}' has no entry node.");
            return;
        }

        activeTree = special.tree;
        activeBranchingOptionId = special.optionId;
        choiceMode = ChoiceMode.Tree;
        ServerShowTreeNode(entry);
    }

    private void ServerChooseTreeOption(int optionIndex)
    {
        if (activeTree == null || !activeTree.TryGetNode(activeNodeId, out NpcDialogueTree.TreeNode node))
            return;

        if (node.kind != NpcDialogueTree.TreeNodeKind.Question || node.choices == null || optionIndex < 0 || optionIndex >= node.choices.Length)
            return;

        NpcDialogueTree.TreeChoice choice = node.choices[optionIndex];
        if (ServerApplyPatienceDelta(choice.patienceDelta))
            return;

        FireEvent(choice.eventId);

        if (!activeTree.TryGetNode(choice.nextNodeId, out NpcDialogueTree.TreeNode next))
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' tree '{activeTree.name}' missing node '{choice.nextNodeId}'.");
            ServerChooseSilence();
            return;
        }

        ServerShowTreeNode(next);
    }

    private void ServerShowTreeNode(NpcDialogueTree.TreeNode node)
    {
        activeNodeId = node.nodeId;

        if (node.kind == NpcDialogueTree.TreeNodeKind.Ending)
        {
            FireEvent(node.eventId);

            if (node.outcome == NpcDialogueTree.EndingOutcome.LockSpecial
                && !string.IsNullOrEmpty(activeBranchingOptionId))
            {
                lockedOptionIds.Add(activeBranchingOptionId);
            }

            string endingLine = string.IsNullOrEmpty(node.guardLine) ? FallbackLine : node.guardLine;
            float seconds = node.replySeconds > 0f ? node.replySeconds : 1.5f;
            ReplyAfter after = node.pissedAfter ? ReplyAfter.Pissed : ReplyAfter.None;
            ClearTreeStateKeepLocks();
            ServerEnterReply(endingLine, seconds, after);
            return;
        }

        sessionPhase.Value = (byte)SessionPhase.Choosing;
        choiceMode = ChoiceMode.Tree;
        RebuildTreeChoiceCache(node);
        float responseSeconds = node.responseSeconds > 0f ? node.responseSeconds : 12f;
        SetAttentionWindow(responseSeconds);
        string guardLine = string.IsNullOrEmpty(node.guardLine) ? FallbackLine : node.guardLine;
        SendChoicesToTalker(guardLine);
    }

    private void ServerChooseSilence()
    {
        if ((SessionPhase)sessionPhase.Value == SessionPhase.Reply)
            return;

        if (choiceMode == ChoiceMode.Tree)
        {
            ClearTreeStateKeepLocks();
        }

        TimedLinePick silence = PickSilenceReply();
        ServerEnterReply(silence.text, silence.seconds, ReplyAfter.Pissed);
    }

    private void ServerEnterReply(string guardLine, float seconds, ReplyAfter after)
    {
        replyAfter = after;
        sessionPhase.Value = (byte)SessionPhase.Reply;
        SetAttentionWindow(Mathf.Max(0.1f, seconds));
        SendReplyToTalker(guardLine);
    }

    private bool ServerApplyPatienceDelta(int delta)
    {
        if (delta == 0)
            return false;

        int next = patience.Value + delta;
        if (next < 0)
            next = 0;

        if (patience.Value >= PatienceMax && delta > 0)
        {
            patience.Value = PatienceMax;
            TimedLinePick breakLine = PickBreakLine();
            ClearTreeStateKeepLocks();
            ServerEnterReply(breakLine.text, breakLine.seconds, ReplyAfter.Break);
            return true;
        }

        if (next > PatienceMax)
        {
            patience.Value = PatienceMax;
            TimedLinePick breakLine = PickBreakLine();
            ClearTreeStateKeepLocks();
            ServerEnterReply(breakLine.text, breakLine.seconds, ReplyAfter.Break);
            return true;
        }

        patience.Value = (byte)next;
        return false;
    }

    private void ServerFinishReply()
    {
        ReplyAfter after = replyAfter;
        replyAfter = ReplyAfter.None;

        if (after == ReplyAfter.Break)
        {
            ServerFinishPatienceBreak();
            return;
        }

        CloseTalkerDialogue();

        if (after == ReplyAfter.Pissed)
            ServerStartPissedLockout();

        if (enemy.CurrentState == EnemyState.Talk)
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
    }

    private void ServerStartPissedLockout()
    {
        isPissed.Value = true;
        pissedUntilServerTime = Time.time + pissedDuration;
        pissedSecondsRemaining.Value = pissedDuration;
    }

    private void ServerFinishPatienceBreak()
    {
        onPatienceBreak?.Invoke();
        CloseTalkerDialogue();

        if (!TryGetTalkerTransform(out Transform talker))
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' patience broke but talker is gone.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
            return;
        }

        ulong talkerClientId = serverTalkerClientId;
        if (!EnemyReaction.TryBeginSpotting(enemy, talkerClientId, PlayerDetectionFilter.Alerted))
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' patience broke but could not start spotting the talker.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.ResumeAfterTalk);
        }
    }

    private void CloseTalkerDialogue()
    {
        if (serverTalkerClientId == NoTalker)
            return;

        CloseDialogueRpc(RpcTarget.Single(serverTalkerClientId, RpcTargetUse.Temp));
    }

    private void RebuildRootChoiceCache(PlayerDisguise disguise)
    {
        hasCachedStallEntry = false;
        cachedStallLine = FallbackLine;
        if (info != null && info.TryGetStallTier(patience.Value, out NpcDialogueInfo.StallTier tier))
        {
            int index = UnityEngine.Random.Range(0, tier.entries.Length);
            cachedStallEntry = tier.entries[index];
            hasCachedStallEntry = true;
            cachedStallLine = string.IsNullOrEmpty(cachedStallEntry.parrotLine) ? FallbackLine : cachedStallEntry.parrotLine;
        }

        hasCachedSpecial1 = false;
        hasCachedSpecial2 = false;
        special1Unlocked = false;
        special2Unlocked = false;
        cachedSpecial1Line = LockedLabel;
        cachedSpecial2Line = LockedLabel;

        int wornId = GetTalkerDisguiseId();
        if (wornId == 0 && disguise != null)
            wornId = disguise.WornDisguiseItemId;

        if (info != null && info.TryGetDisguiseSetByItemId(wornId, out NpcDialogueInfo.DisguiseDialogueSet set))
        {
            ResolveSpecialOption(set.optionA, disguise, out cachedSpecial1, out hasCachedSpecial1, out special1Unlocked, out cachedSpecial1Line);
            ResolveSpecialOption(set.optionB, disguise, out cachedSpecial2, out hasCachedSpecial2, out special2Unlocked, out cachedSpecial2Line);
        }

        cachedEnabledMask = 0;
        cachedEnabledMask |= 1 << 0;
        if (special1Unlocked)
            cachedEnabledMask |= 1 << 1;
        if (special2Unlocked)
            cachedEnabledMask |= 1 << 2;
        cachedEnabledMask |= 1 << 3;
    }

    private void ResolveSpecialOption(
        NpcDialogueInfo.SpecialOption option,
        PlayerDisguise disguise,
        out NpcDialogueInfo.SpecialOption resolved,
        out bool hasOption,
        out bool unlocked,
        out string label)
    {
        resolved = option;
        hasOption = !string.IsNullOrEmpty(option.optionId) || !string.IsNullOrEmpty(option.parrotLine);
        unlocked = false;
        label = LockedLabel;

        if (!hasOption)
            return;

        if (lockedOptionIds.Contains(option.optionId))
            return;

        bool disguiseOk = true;
        int activeDisguiseId = GetTalkerDisguiseId();
        if (activeDisguiseId <= 0 && (disguise == null || disguise.WornDisguiseItemId <= 0))
            disguiseOk = false;

        bool contextOk = true;
        bool manualOk = true;
        SpecialGate gate = FindGate(option.optionId);
        if (gate != null)
        {
            contextOk = gate.contextVolume == null
                || (TryGetTalkerTransform(out Transform talker) && gate.contextVolume.ContainsPoint(talker.position));

            manualOk = !gate.requireManualUnlock
                || gate.manualUnlocked
                || manualUnlockedOptionIds.Contains(option.optionId);
        }

        unlocked = disguiseOk && contextOk && manualOk;
        label = unlocked
            ? (string.IsNullOrEmpty(option.parrotLine) ? FallbackLine : option.parrotLine)
            : LockedLabel;
    }

    private void RebuildTreeChoiceCache(NpcDialogueTree.TreeNode node)
    {
        cachedTreeLabels = new[] { FallbackLine, FallbackLine, FallbackLine, FallbackLine };
        cachedEnabledMask = 0;

        if (node.choices == null)
            return;

        int count = Mathf.Min(4, node.choices.Length);
        for (int i = 0; i < count; i++)
        {
            string line = node.choices[i].parrotLine;
            cachedTreeLabels[i] = string.IsNullOrEmpty(line) ? FallbackLine : line;
            cachedEnabledMask |= (byte)(1 << i);
        }
    }

    private void SendChoicesToTalker(string guardLine)
    {
        if (serverTalkerClientId == NoTalker)
            return;

        string label0;
        string label1;
        string label2;
        string label3;
        byte mask = cachedEnabledMask;
        bool allowSilence;

        if (choiceMode == ChoiceMode.Tree)
        {
            label0 = cachedTreeLabels[0];
            label1 = cachedTreeLabels[1];
            label2 = cachedTreeLabels[2];
            label3 = cachedTreeLabels[3];
            allowSilence = false;
        }
        else
        {
            label0 = cachedStallLine;
            label1 = cachedSpecial1Line;
            label2 = cachedSpecial2Line;
            label3 = SilenceLabel;
            allowSilence = true;
        }

        ShowChoicesRpc(
            LocalizationHelper.GetDialogueKey(info != null ? info.NpcName : "Guard"),
            LocalizationHelper.GetDialogueKey(guardLine),
            LocalizationHelper.GetDialogueKey(label0),
            LocalizationHelper.GetDialogueKey(label1),
            LocalizationHelper.GetDialogueKey(label2),
            LocalizationHelper.GetDialogueKey(label3),
            mask,
            patience.Value,
            AttentionNormalized,
            allowSilence,
            RpcTarget.Single(serverTalkerClientId, RpcTargetUse.Temp));
    }

    private void SendReplyToTalker(string guardLine)
    {
        if (serverTalkerClientId == NoTalker)
            return;

        ShowReplyRpc(LocalizationHelper.GetDialogueKey(guardLine), RpcTarget.Single(serverTalkerClientId, RpcTargetUse.Temp));
    }

    private void SetAttentionWindow(float seconds)
    {
        float window = Mathf.Max(0.1f, seconds);
        attentionWindow.Value = window;
        attentionRemaining.Value = window;
    }

    private float ResolvePatienceMultiplier()
    {
        if (patienceTimeMultiplier == null || patienceTimeMultiplier.Length == 0)
            return 1f;

        int index = Mathf.Clamp(patience.Value, 0, patienceTimeMultiplier.Length - 1);
        return Mathf.Max(0.05f, patienceTimeMultiplier[index]);
    }

    private struct TimedLinePick
    {
        public string text;
        public float seconds;
    }

    private TimedLinePick PickOpeningLine()
    {
        int disguiseId = GetTalkerDisguiseId();

        // 1. Se houver branch específico de disfarce na sequência ou falas sequenciais ativas:
        if (info != null && sequence.TryNext(info, disguiseId, out string seqLine))
        {
            return new TimedLinePick
            {
                text = string.IsNullOrEmpty(seqLine) ? FallbackLine : seqLine,
                seconds = 8f
            };
        }

        // 2. Novo sistema: openingLines configuradas
        if (info != null && info.OpeningCount > 0)
        {
            NpcDialogueInfo.TimedLine line = info.GetOpeningLine(UnityEngine.Random.Range(0, info.OpeningCount));
            return new TimedLinePick
            {
                text = string.IsNullOrEmpty(line.text) ? FallbackLine : line.text,
                seconds = line.seconds > 0f ? line.seconds : 8f
            };
        }

        return new TimedLinePick { text = FallbackLine, seconds = 8f };
    }

    private TimedLinePick PickSilenceReply()
    {
        if (info == null || info.SilenceReplyCount == 0)
            return new TimedLinePick { text = FallbackLine, seconds = 1.5f };

        NpcDialogueInfo.TimedLine line = info.GetSilenceReply(UnityEngine.Random.Range(0, info.SilenceReplyCount));
        return new TimedLinePick
        {
            text = string.IsNullOrEmpty(line.text) ? FallbackLine : line.text,
            seconds = line.seconds > 0f ? line.seconds : 1.5f
        };
    }

    private TimedLinePick PickBreakLine()
    {
        if (info == null || info.BreakLineCount == 0)
            return new TimedLinePick { text = "That's it. You're coming with me.", seconds = 2f };

        NpcDialogueInfo.TimedLine line = info.GetBreakLine(UnityEngine.Random.Range(0, info.BreakLineCount));
        return new TimedLinePick
        {
            text = string.IsNullOrEmpty(line.text) ? "That's it. You're coming with me." : line.text,
            seconds = line.seconds > 0f ? line.seconds : 2f
        };
    }

    private void FireEvent(string eventId)
    {
        if (string.IsNullOrEmpty(eventId))
            return;

        if (events == null)
        {
            Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' has no event bindings for '{eventId}'.");
            return;
        }

        for (int i = 0; i < events.Length; i++)
        {
            if (events[i] != null && events[i].eventId == eventId)
            {
                events[i].onFired?.Invoke();
                return;
            }
        }

        Debug.LogError($"[{nameof(NpcDialogue)}] '{name}' unknown dialogue eventId '{eventId}'.");
    }

    private SpecialGate FindGate(string optionId)
    {
        if (gates == null || string.IsNullOrEmpty(optionId))
            return null;

        for (int i = 0; i < gates.Length; i++)
        {
            if (gates[i] != null && gates[i].optionId == optionId)
                return gates[i];
        }

        return null;
    }

    private void ClearTreeState()
    {
        activeTree = null;
        activeNodeId = string.Empty;
        activeBranchingOptionId = string.Empty;
        choiceMode = ChoiceMode.Root;
    }

    private void ClearTreeStateKeepLocks()
    {
        ClearTreeState();
    }

    private void ApplyPendingRestWake()
    {
        EnemyRestController rest = GetComponent<EnemyRestController>();
        if (rest == null)
        {
            pendingRestAfterTalk = false;
            pendingWakeAfterTalk = false;
            return;
        }

        if (pendingWakeAfterTalk)
        {
            pendingWakeAfterTalk = false;
            rest.SetRestingServer(false);
        }

        if (pendingRestAfterTalk)
        {
            pendingRestAfterTalk = false;
            rest.SetRestingServer(true);
        }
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

    private bool TryGetTalkerTransform(out Transform talker)
    {
        talker = null;
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.ConnectedClients.TryGetValue(serverTalkerClientId, out NetworkClient client))
            return false;

        if (client.PlayerObject == null || !client.PlayerObject.IsSpawned)
            return false;

        talker = client.PlayerObject.transform;
        return true;
    }

    private int GetTalkerDisguiseId()
    {
        if (!TryGetTalkerTransform(out Transform talker))
            return 0;

        if (talker.TryGetComponent(out PlayerInfiltrator infiltrator) && infiltrator.ActiveDisguiseId > 0)
            return infiltrator.ActiveDisguiseId;

        if (talker.TryGetComponent(out PlayerDisguise disguise) && disguise.WornDisguiseItemId > 0)
            return disguise.WornDisguiseItemId;

        return 0;
    }

    private bool TryGetTalkerPlayer(out PlayerDisguise disguise)
    {
        disguise = null;
        if (!TryGetTalkerTransform(out Transform talker))
            return false;

        return talker.TryGetComponent(out disguise);
    }

    #endregion
}
