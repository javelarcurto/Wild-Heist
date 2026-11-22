using System.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>Server: optional guard rest — vision stays active; noise and dispatch suppressed until awake.</summary>
[AddComponentMenu("Wild Heist/NPC/Modifiers/Enemy Rest Controller")]
public class EnemyRestController : NetworkBehaviour
{
    [SerializeField] private bool startsResting;
    [SerializeField] private PatrolPath restPatrolPath;
    [SerializeField] private PatrolPath awakePatrolPath;
    [SerializeField] private NpcDialogueInfo dialogueWhileResting;
    [SerializeField] private NpcDialogueInfo dialogueWhileAwake;

    [Header("Wake")]
    [SerializeField] private string wakeAnimationTrigger = "";

    private readonly NetworkVariable<bool> isResting = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private Enemy enemy;
    private PatrolBehavior patrol;
    private NoiseHearing hearing;
    private NpcDialogue dialogue;
    private EnemyAnimationDriver animationDriver;
    private bool applyRestWhenPatrolReady;
    private AlarmSystem subscribedAlarm;

    public bool IsResting => isResting.Value;
    public bool SuppressesNoise => isResting.Value;
    public bool SuppressesDispatch => isResting.Value;
    public bool RestEnabled => HasRestConfiguration;
    public PatrolPath RestPatrolPath => restPatrolPath;
    public PatrolPath AwakePatrolPath => awakePatrolPath;

    private bool HasRestConfiguration =>
        restPatrolPath != null && dialogueWhileResting != null;

    private bool HasAuthoringRestFields =>
        startsResting
        || restPatrolPath != null
        || dialogueWhileResting != null
        || dialogueWhileAwake != null
        || !string.IsNullOrEmpty(wakeAnimationTrigger);

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        patrol = GetComponent<PatrolBehavior>();
        hearing = GetComponent<NoiseHearing>();
        dialogue = GetComponent<NpcDialogue>();
        animationDriver = GetComponent<EnemyAnimationDriver>();

        if (awakePatrolPath == null && patrol != null)
            awakePatrolPath = patrol.Path;

        if (HasRestConfiguration)
            return;

        if (HasAuthoringRestFields)
        {
            Debug.LogError(
                $"[{nameof(EnemyRestController)}] '{name}' has incomplete rest setup. Assign both {nameof(restPatrolPath)} and {nameof(dialogueWhileResting)} to enable rest; until then this guard uses default patrol and dialogue.");
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer || !HasRestConfiguration)
            return;

        if (enemy != null && !NpcArchetypeRules.CanRest(enemy.Archetype))
        {
            Debug.LogError($"[{nameof(EnemyRestController)}] '{name}' archetype {enemy.Archetype} cannot rest.");
            return;
        }

        if (awakePatrolPath == null)
            Debug.LogError($"[{nameof(EnemyRestController)}] '{name}' has no {nameof(awakePatrolPath)}. Assign it or keep {nameof(PatrolBehavior.Path)} on the prefab.");

        if (dialogueWhileAwake == null && dialogue != null)
            dialogueWhileAwake = dialogue.DefaultDialogueInfo;

        enemy.OnStateChanged += HandleEnemyStateChanged;
        StartCoroutine(SubscribeToAlarmWhenReady());

        if (startsResting)
        {
            if (enemy.CurrentState == EnemyState.Patrol)
                SetRestingServer(true);
            else
                applyRestWhenPatrolReady = true;
        }
        else
            ApplyAwakeDialogue();
    }

    public override void OnNetworkDespawn()
    {
        if (enemy != null)
            enemy.OnStateChanged -= HandleEnemyStateChanged;

        if (IsServer && subscribedAlarm != null)
            subscribedAlarm.AlarmLevelChanged -= HandleAlarmLevelChanged;

        base.OnNetworkDespawn();
    }

    private void HandleEnemyStateChanged(EnemyState previous, EnemyState current)
    {
        if (!IsServer)
            return;

        if (applyRestWhenPatrolReady && current == EnemyState.Patrol)
        {
            applyRestWhenPatrolReady = false;
            SetRestingServer(true);
            return;
        }

        if (!isResting.Value)
            return;

        if (current == EnemyState.Chase
            || current == EnemyState.RaiseAlarm
            || current == EnemyState.Investigate)
        {
            SetRestingServer(false);
        }
    }

    private IEnumerator SubscribeToAlarmWhenReady()
    {
        while (IsServer)
        {
            if (AlarmSystem.Instance != null)
            {
                subscribedAlarm = AlarmSystem.Instance;
                subscribedAlarm.AlarmLevelChanged += HandleAlarmLevelChanged;

                if (isResting.Value && subscribedAlarm.Level > 0)
                    SetRestingServer(false);

                yield break;
            }

            yield return null;
        }
    }

    /// <summary>Server: toggle rest. Enter rest only from Patrol.</summary>
    public void SetRestingServer(bool resting)
    {
        if (!IsServer || !HasRestConfiguration)
            return;

        if (isResting.Value == resting)
            return;

        if (resting)
        {
            if (enemy.CurrentState != EnemyState.Patrol)
            {
                Debug.LogError($"[{nameof(EnemyRestController)}] '{name}' cannot enter rest from state {enemy.CurrentState}. Use Patrol only.");
                return;
            }

            isResting.Value = true;
            hearing?.SetListeningEnabled(false);
            dialogue?.ServerApplyDialogueInfo(dialogueWhileResting);
            patrol?.SetPatrolPath(restPatrolPath, true);
            return;
        }

        isResting.Value = false;
        hearing?.SetListeningEnabled(true);
        ApplyAwakeDialogue();

        if (awakePatrolPath != null && patrol != null)
            patrol.SetPatrolPath(awakePatrolPath, true);

        if (!string.IsNullOrEmpty(wakeAnimationTrigger))
        {
            if (animationDriver != null)
                animationDriver.PlayTrigger(wakeAnimationTrigger);
            else
            {
                Animator animator = GetComponentInChildren<Animator>();
                if (animator != null)
                    animator.SetTrigger(wakeAnimationTrigger);
            }
        }
    }

    private void ApplyAwakeDialogue()
    {
        if (dialogue == null || dialogueWhileAwake == null)
            return;

        dialogue.ServerApplyDialogueInfo(dialogueWhileAwake);
    }

    private void HandleAlarmLevelChanged(int newLevel)
    {
        if (!IsServer || !isResting.Value || newLevel != 1)
            return;

        SetRestingServer(false);
    }
}
