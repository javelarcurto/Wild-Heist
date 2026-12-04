using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(PlayerNetworkController))]
public class PlayerSuspicion : NetworkBehaviour
{
    [SerializeField, Min(0f)] private float suspicionLinger = 0.5f;
    [SerializeField] private bool logSuspicion;

    private readonly NetworkVariable<SuspiciousAction> replicatedActions = new(SuspiciousAction.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> replicatedIsBeingReactedTo = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> replicatedIsSpottedByInvestigatingNpc = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly HashSet<Enemy> reactingEnemies = new();
    private readonly HashSet<Enemy> investigateSpotters = new();

    private PlayerNetworkController networkController;
    private PlayerCarry playerCarry;
    private PlayerInfiltrator playerInfiltrator;
    private bool isInfiltrator;
    private bool isTrespassing;

    private SuspiciousInteraction activeInteraction;
    private ulong activeInteractionClientId;
    private float activeInteractionElapsed;

    private bool isClimbing;
    private ulong climbingClientId;
    private bool lastReportedClimb;
    private bool isPickpocketing;

    private SuspiciousAction lingeringActions;
    private float lastSuspiciousTime = float.NegativeInfinity;

    public SuspiciousAction Current => replicatedActions.Value;
    public bool IsSuspiciousServer => ResolveServerActions() != SuspiciousAction.None;
    public bool IsPickpocketingServer => isPickpocketing;
    public bool IsBeingReactedTo => replicatedIsBeingReactedTo.Value;
    public bool IsSpottedByInvestigatingNpc => replicatedIsSpottedByInvestigatingNpc.Value;

    private void Awake()
    {
        networkController = GetComponent<PlayerNetworkController>();
        playerCarry = GetComponent<PlayerCarry>();
        playerInfiltrator = GetComponent<PlayerInfiltrator>();
        isInfiltrator = playerInfiltrator != null;
    }

    public override void OnNetworkDespawn()
    {
        ClearServerState();
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer)
            return;

        TickServerActivity(Time.deltaTime);

        bool isProtectedByDisguise = isInfiltrator && playerInfiltrator != null && playerInfiltrator.HasActiveDisguise;
        isTrespassing = !isProtectedByDisguise && GameArea.IsRestricted(transform.position);

        SuspiciousAction resolved = ResolveServerActions();
        if (replicatedActions.Value != resolved)
        {
            if (logSuspicion)
                Debug.Log($"[{nameof(PlayerSuspicion)}] '{name}' {replicatedActions.Value} -> {resolved}");

            replicatedActions.Value = resolved;
        }
    }

    public void SetPickpocketingServer(bool active)
    {
        if (!IsSpawned || !IsServer)
            return;

        if (isPickpocketing == active)
            return;

        if (!active && isPickpocketing)
            MarkLingering(SuspiciousAction.Pickpocketing);

        isPickpocketing = active;

        SuspiciousAction resolved = ResolveServerActions();
        if (replicatedActions.Value != resolved)
            replicatedActions.Value = resolved;
    }

    public void SetReactingEnemyServer(Enemy enemy, bool reacting)
    {
        if (enemy == null)
            return;

        if (reacting)
            reactingEnemies.Add(enemy);
        else
            reactingEnemies.Remove(enemy);

        reactingEnemies.RemoveWhere(reactor => reactor == null);

        if (IsSpawned && IsServer)
            replicatedIsBeingReactedTo.Value = reactingEnemies.Count > 0;
    }

    public void SetInvestigateSpotterServer(Enemy enemy, bool spotting)
    {
        if (enemy == null)
            return;

        if (spotting)
            investigateSpotters.Add(enemy);
        else
            investigateSpotters.Remove(enemy);

        investigateSpotters.RemoveWhere(spotter => spotter == null);

        if (IsSpawned && IsServer)
            replicatedIsSpottedByInvestigatingNpc.Value = investigateSpotters.Count > 0;
    }

    #region Local (controlling client)

    public void ReportActivity(SuspiciousInteraction target, InteractionNoisePhase phase)
    {
        if (target == null || !IsSpawned || !networkController.IsLocallyControlled)
            return;

        if (!target.IsSpawned)
        {
            Debug.LogError($"[{nameof(PlayerSuspicion)}] {nameof(SuspiciousInteraction)} on '{target.name}' is not spawned. It needs a {nameof(NetworkObject)} on its GameObject or a parent.");
            return;
        }

        ReportActivityRpc(new NetworkBehaviourReference(target), phase);
    }

    public void BeginActivity(SuspiciousInteraction target) => ReportActivity(target, InteractionNoisePhase.Begin);

    public void EndActivity(SuspiciousInteraction target, bool completed) =>
        ReportActivity(target, completed ? InteractionNoisePhase.Complete : InteractionNoisePhase.Cancel);

    public void ReportClimb(bool climbing)
    {
        if (!IsSpawned || !networkController.IsLocallyControlled || climbing == lastReportedClimb)
            return;

        lastReportedClimb = climbing;
        ReportClimbRpc(climbing);
    }

    #endregion
    #region Server

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReportActivityRpc(NetworkBehaviourReference targetRef, InteractionNoisePhase phase, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        if (networkController.ControllingClientId != senderClientId)
            return;

        if (!targetRef.TryGet(out SuspiciousInteraction target) || target.Action == SuspiciousAction.None)
            return;

        switch (phase)
        {
            case InteractionNoisePhase.Begin:
                if (!IsWithinDistance(target))
                    return;

                activeInteraction = target;
                activeInteractionClientId = senderClientId;
                activeInteractionElapsed = 0f;
                break;

            case InteractionNoisePhase.Cancel:
            case InteractionNoisePhase.Complete:
                if (activeInteraction == target)
                    EndActivityServer();
                break;

            case InteractionNoisePhase.Instant:
                if (IsWithinDistance(target))
                    MarkLingering(target.Action);
                break;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReportClimbRpc(bool climbing, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        if (networkController.ControllingClientId != senderClientId)
            return;

        if (!climbing && isClimbing)
            MarkLingering(SuspiciousAction.Climbing);

        isClimbing = climbing;
        climbingClientId = senderClientId;
    }

    private void TickServerActivity(float deltaTime)
    {
        if (isClimbing && networkController.ControllingClientId != climbingClientId)
            isClimbing = false;

        if (activeInteraction == null)
            return;

        if (networkController.ControllingClientId != activeInteractionClientId)
        {
            EndActivityServer();
            return;
        }

        activeInteractionElapsed += deltaTime;
        if (activeInteractionElapsed > activeInteraction.MaxActivityDuration || !IsWithinDistance(activeInteraction))
            EndActivityServer();
    }

    private SuspiciousAction ResolveServerActions()
    {
        SuspiciousAction live = SuspiciousAction.None;

        if (activeInteraction != null)
            live |= activeInteraction.Action;

        if (isClimbing)
            live |= SuspiciousAction.Climbing;

        if (IsCarryingSuspiciousObject())
            live |= SuspiciousAction.Carrying;

        if (isTrespassing)
            live |= SuspiciousAction.Trespassing;

        if (isPickpocketing)
            live |= SuspiciousAction.Pickpocketing;

        if (live != SuspiciousAction.None)
        {
            lingeringActions = live;
            lastSuspiciousTime = Time.time;
            return live;
        }

        return Time.time - lastSuspiciousTime <= suspicionLinger ? lingeringActions : SuspiciousAction.None;
    }

    private bool IsCarryingSuspiciousObject()
    {
        if (playerCarry == null || !playerCarry.IsCarrying())
            return false;

        Carryable carryable = playerCarry.GetCarriedObject();
        return carryable == null || carryable.IsSuspiciousToCarry;
    }

    private void EndActivityServer()
    {
        if (activeInteraction != null)
            MarkLingering(activeInteraction.Action);

        activeInteraction = null;
        activeInteractionElapsed = 0f;
    }

    private void MarkLingering(SuspiciousAction action)
    {
        if (Time.time - lastSuspiciousTime > suspicionLinger)
            lingeringActions = SuspiciousAction.None;

        lingeringActions |= action;
        lastSuspiciousTime = Time.time;
    }

    private void ClearServerState()
    {
        activeInteraction = null;
        activeInteractionElapsed = 0f;
        isClimbing = false;
        isTrespassing = false;
        isPickpocketing = false;
        lastReportedClimb = false;
        reactingEnemies.Clear();
        investigateSpotters.Clear();
        lingeringActions = SuspiciousAction.None;
        lastSuspiciousTime = float.NegativeInfinity;
    }

    private bool IsWithinDistance(SuspiciousInteraction target)
    {
        float maxDistance = target.MaxDistance;
        return (target.transform.position - transform.position).sqrMagnitude <= maxDistance * maxDistance;
    }

    #endregion
}