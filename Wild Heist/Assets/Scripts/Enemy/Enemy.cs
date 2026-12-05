using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NavMeshMovement))]
[RequireComponent(typeof(PatrolBehavior))]
[RequireComponent(typeof(PlayerDetection))]
[AddComponentMenu("Wild Heist/NPC/Core/Enemy")]
public class Enemy : NetworkBehaviour
{
    [FormerlySerializedAs("kind")]
    [SerializeField] private NpcArchetype archetype = NpcArchetype.Patroller;

    private NavMeshAgent agent;
    private NavMeshMovement movement;
    private PatrolBehavior patrol;
    private ChaseBehavior chase;
    private AlarmBehavior alarm;
    private InvestigateBehavior investigate;
    private NoiseHearing hearing;
    private PlayerDetection detection;
    private NpcDialogue dialogue;
    private GuardReportBehavior guardReport;
    private EnemyRestController rest;
    private NpcRoutine routine;
    private EnemyAnimationDriver animationDriver;
    private NetworkAnimator networkAnimator;
    private SightConfirmBehavior sightConfirm;
    private readonly Dictionary<EnemyState, IEnemyStateHandler> stateHandlers = new();
    private IEnemyStateHandler currentHandler;
    private readonly NetworkVariable<EnemyState> replicatedState = new(
        EnemyState.Patrol,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<bool> isDisabled = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    [Header("Knockout Settings")]
    [SerializeField] private float defaultKnockoutDuration = 5f;
    [SerializeField] private float slipCooldown = 1.5f;

    [Header("Knockout Animation Hooks")]
    [SerializeField] private Animator animator;
    [SerializeField] private string slipAnimationTrigger = "";
    [SerializeField] private string recoverAnimationTrigger = "";

    private float lastKnockoutEndTime = -100f;
    private PlayerSuspicion reactionTarget;
    private PrisonCage assignedPost;
    private Vector3 postPosition;
    private Quaternion postRotation;
    private bool hasPostPose;

    public NpcArchetype Archetype => archetype;
    public EnemyKind Kind => NpcArchetypeRules.DerivedKind(archetype);
    public bool IsDisabled => isDisabled.Value;
    public PatrolBehavior Patrol => patrol;
    public ChaseBehavior Chase => chase;
    public AlarmBehavior Alarm => alarm;
    public InvestigateBehavior Investigate => investigate;
    public NoiseHearing Hearing => hearing;
    public PlayerDetection Detection => detection;
    public NpcDialogue Dialogue => dialogue;
    public GuardReportBehavior GuardReport => guardReport;
    public EnemyRestController Rest => rest;
    public NpcRoutine Routine => routine;
    public EnemyAnimationDriver AnimationDriver => animationDriver;
    public SightConfirmBehavior SightConfirm => sightConfirm;
    public NavMeshMovement Movement => movement;
    public NavMeshAgent Agent => agent;
    public EnemyState CurrentState => replicatedState.Value;
    public float DefaultKnockoutDuration => defaultKnockoutDuration;
    public float SlipCooldown => slipCooldown;
    public bool CanSlip => !isDisabled.Value && replicatedState.Value != EnemyState.KnockedOut && Time.time >= lastKnockoutEndTime + slipCooldown;
    public PrisonCage AssignedPost => assignedPost;
    public bool HasAssignedPost => assignedPost != null;
    public bool HasPostPose => hasPostPose;
    public Vector3 PostPosition => postPosition;
    public Quaternion PostRotation => postRotation;

    /// <summary>Todos os peers: estado replicado mudou (anterior, novo).</summary>
    public event System.Action<EnemyState, EnemyState> OnStateChanged;
    public event System.Action OnKnockedOut;
    public event System.Action OnRecovered;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        movement = GetComponent<NavMeshMovement>();
        patrol = GetComponent<PatrolBehavior>();
        chase = GetComponent<ChaseBehavior>();
        alarm = GetComponent<AlarmBehavior>();
        investigate = GetComponent<InvestigateBehavior>();
        hearing = GetComponent<NoiseHearing>();
        detection = GetComponent<PlayerDetection>();
        dialogue = GetComponent<NpcDialogue>();
        guardReport = GetComponent<GuardReportBehavior>();
        rest = GetComponent<EnemyRestController>();
        routine = GetComponent<NpcRoutine>();
        animationDriver = GetComponent<EnemyAnimationDriver>();
        networkAnimator = GetComponent<NetworkAnimator>();
        sightConfirm = GetComponent<SightConfirmBehavior>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        stateHandlers[EnemyState.Patrol] = new PatrolStateHandler();

        if (chase != null)
            stateHandlers[EnemyState.Chase] = new ChaseStateHandler();

        if (alarm != null)
            stateHandlers[EnemyState.RaiseAlarm] = new AlarmStateHandler();

        if (investigate != null)
            stateHandlers[EnemyState.Investigate] = new InvestigateStateHandler();

        if (dialogue != null)
            stateHandlers[EnemyState.Talk] = new TalkStateHandler();

        if (guardReport != null)
            stateHandlers[EnemyState.ReportToGuard] = new ReportToGuardStateHandler();

        stateHandlers[EnemyState.ReceiveReport] = new ReceiveReportStateHandler();
        stateHandlers[EnemyState.KnockedOut] = new KnockedOutStateHandler();
        stateHandlers[EnemyState.CagePatrol] = new CagePatrolStateHandler();
        stateHandlers[EnemyState.Spotting] = new SpottingStateHandler();
    }

    public void SetAssignedPost(PrisonCage cage)
    {
        assignedPost = cage;
    }

    public void ClearAssignedPost()
    {
        assignedPost = null;
        patrol?.EndTemporaryPatrol();
    }

    public void CapturePostPose()
    {
        postPosition = transform.position;
        postRotation = transform.rotation;
        hasPostPose = true;
    }

    /// <summary>Server: jaula liberada ou destruída — volta à rota original se este posto ainda era o dele.</summary>
    public void ReturnFromPrisonPost(PrisonCage cage)
    {
        if (!IsServer)
            return;

        if (assignedPost != null && assignedPost != cage)
            return;

        assignedPost = null;
        patrol?.EndTemporaryPatrol();

        if (replicatedState.Value == EnemyState.CagePatrol || replicatedState.Value == EnemyState.Chase)
            ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public bool Slip(float duration = 0f)
    {
        if (!IsServer || isDisabled.Value)
            return false;

        if (!CanSlip)
            return false;

        ChangeState(EnemyState.KnockedOut, duration > 0f ? duration : defaultKnockoutDuration);
        return true;
    }

    public void TriggerKnockedOutAnimation()
    {
        if (animationDriver != null)
            animationDriver.PlayTrigger(slipAnimationTrigger);
        else if (!string.IsNullOrEmpty(slipAnimationTrigger))
            TriggerFallbackAnimation(slipAnimationTrigger);

        OnKnockedOut?.Invoke();
    }

    public void TriggerRecoverAnimation()
    {
        if (animationDriver != null)
            animationDriver.PlayTrigger(recoverAnimationTrigger);
        else if (!string.IsNullOrEmpty(recoverAnimationTrigger))
            TriggerFallbackAnimation(recoverAnimationTrigger);

        OnRecovered?.Invoke();
    }

    private void TriggerFallbackAnimation(string triggerName)
    {
        if (networkAnimator != null && networkAnimator.IsSpawned)
        {
            networkAnimator.SetTrigger(triggerName);
            return;
        }

        if (animator != null)
            animator.SetTrigger(triggerName);
    }

    public void SetKnockedOutEnded()
    {
        lastKnockoutEndTime = Time.time;
    }

    private void Update()
    {
        if (!IsServer || isDisabled.Value)
            return;

        if (hearing != null)
        {
            bool canTrigger = currentHandler != null
                && investigate != null
                && replicatedState.Value == EnemyState.Patrol
                && NpcArchetypeRules.ListensToNoise(archetype)
                && (rest == null || !rest.SuppressesNoise);
            hearing.Tick(Time.deltaTime, canTrigger);
        }

        animationDriver?.Tick(this);
        currentHandler?.Tick(this);
    }

    public void SetDisabled(bool disabled)
    {
        if (!IsServer)
            return;

        if (isDisabled.Value == disabled)
            return;

        isDisabled.Value = disabled;

        if (disabled)
        {
            StopAllCoroutines();
            currentHandler?.Exit(this);
            currentHandler = null;
            ReleaseReactionTarget();

            if (assignedPost != null)
            {
                PrisonCage post = assignedPost;
                assignedPost = null;
                post.DetachGuard();
                patrol.EndTemporaryPatrol();
            }

            patrol.StopPatrol();
            chase?.StopChase();
            investigate?.Stop();
            hearing?.ResetNoise();
            movement.StopMoving();
            replicatedState.Value = EnemyState.Patrol;
            return;
        }

        StartBehavior();
    }

    public void ChangeState(EnemyState newState, object context = null)
    {
        if (!IsServer || isDisabled.Value)
            return;

        if (currentHandler != null && replicatedState.Value == newState)
            return;

        if (!stateHandlers.TryGetValue(newState, out IEnemyStateHandler nextHandler))
        {
            Debug.LogError($"[{nameof(Enemy)}] '{name}' has no handler for state {newState}. Add the matching reaction component.");
            return;
        }

        currentHandler?.Exit(this);
        ReleaseReactionTarget();
        replicatedState.Value = newState;
        currentHandler = nextHandler;

        if (IsReactionState(newState))
        {
            if (context is ulong targetClientId)
                AcquireReactionTarget(targetClientId);
            else if (context is GuardReportContext reportContext)
                AcquireReactionTarget(reportContext.ClientId);
        }

        currentHandler.Enter(this, context);
    }

    private static bool IsReactionState(EnemyState state)
    {
        return state == EnemyState.Chase
            || state == EnemyState.RaiseAlarm
            || state == EnemyState.ReportToGuard;
    }

    private void AcquireReactionTarget(ulong clientId)
    {
        if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            return;

        if (!client.PlayerObject.TryGetComponent(out reactionTarget))
            return;

        reactionTarget.SetReactingEnemyServer(this, true);
    }

    private void ReleaseReactionTarget()
    {
        if (reactionTarget != null)
            reactionTarget.SetReactingEnemyServer(this, false);

        reactionTarget = null;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        replicatedState.OnValueChanged += HandleReplicatedStateChanged;

        if (IsServer)
        {
            List<string> errors = new();
            List<string> warnings = new();
            NpcArchetypeRules.TryValidate(this, errors, warnings);
            for (int i = 0; i < errors.Count; i++)
                Debug.LogError(errors[i]);
            for (int i = 0; i < warnings.Count; i++)
                Debug.LogWarning(warnings[i]);

            if (!detection.TryValidateConfiguration(out string detectionError))
            {
                Debug.LogError(detectionError);
                return;
            }

            if (!patrol.TryValidateConfiguration(out string configError))
            {
                Debug.LogError(configError);
                return;
            }

            if (investigate != null && hearing == null && NpcArchetypeRules.ListensToNoise(archetype))
                Debug.LogError($"[{nameof(Enemy)}] '{name}' has {nameof(InvestigateBehavior)} but no {nameof(NoiseHearing)}. Add {nameof(NoiseHearing)} or remove the investigate reaction.");

            if (routine != null && !routine.TryValidate(out List<string> routineErrors))
            {
                for (int i = 0; i < routineErrors.Count; i++)
                    Debug.LogError(routineErrors[i]);
            }

            if (NpcArchetypeRules.IsDispatchReceiver(archetype) && investigate != null)
                GuardDispatchSystem.RegisterGuard(this);

            if (!isDisabled.Value)
                StartBehavior();
        }
        else
        {
            agent.enabled = false;
            patrol.StopPatrol();
            chase?.StopChase();
        }
    }

    private void StartBehavior()
    {
        CapturePostPose();

        if (!NpcArchetypeRules.UsesAgent(archetype))
        {
            DisableAgentForRotationPatrol();
            ChangeState(EnemyState.Patrol);
            return;
        }

        if (patrol.Mode == PatrolMode.Rotation)
        {
            agent.enabled = true;
            StartCoroutine(StartBehaviorWhenNavMeshReady(keepAgentForRotation: true));
            return;
        }

        agent.enabled = true;
        StartCoroutine(StartBehaviorWhenNavMeshReady(keepAgentForRotation: false));
    }

    private void DisableAgentForRotationPatrol()
    {
        if (agent == null)
            return;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        agent.enabled = false;
    }

    private IEnumerator StartBehaviorWhenNavMeshReady(bool keepAgentForRotation)
    {
        const float sampleRadius = 5f;
        const float timeoutSeconds = 5f;
        float elapsed = 0f;
        NavMeshHit hit;

        while (!NavMesh.SamplePosition(transform.position, out hit, sampleRadius, NavMesh.AllAreas))
        {
            elapsed += Time.deltaTime;
            if (elapsed >= timeoutSeconds)
            {
                Debug.LogError($"[{nameof(Enemy)}] NavMesh not found near '{name}' at {transform.position}. Check bake and agent placement.");
                yield break;
            }

            yield return null;
        }

        agent.Warp(hit.position);
        CapturePostPose();

        if (!agent.isOnNavMesh)
        {
            Debug.LogError($"[{nameof(Enemy)}] Failed to place '{name}' on NavMesh after warp.");
            yield break;
        }

        if (keepAgentForRotation)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.updateRotation = false;
        }

        ChangeState(EnemyState.Patrol);
    }

    private void HandleReplicatedStateChanged(EnemyState previous, EnemyState current)
    {
        OnStateChanged?.Invoke(previous, current);
    }

    public override void OnNetworkDespawn()
    {
        replicatedState.OnValueChanged -= HandleReplicatedStateChanged;
        currentHandler?.Exit(this);
        currentHandler = null;
        if (IsServer)
        {
            GuardDispatchSystem.UnregisterGuard(this);
            ReleaseReactionTarget();
        }

        patrol.StopPatrol();
        chase?.StopChase();
        investigate?.Stop();
        base.OnNetworkDespawn();
    }
}
