using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

[AddComponentMenu("Wild Heist/NPC/Presentation/Enemy Animation Driver")]
public class EnemyAnimationDriver : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private string speedParameter = "Speed";
    [SerializeField] private string runParameter = "Run";
    [SerializeField] private string attackParameter = "Attack";

    private NavMeshAgent agent;
    private PatrolBehavior patrol;
    private NetworkAnimator networkAnimator;
    private bool loggedMissingSpeed;
    private bool loggedMissingRun;
    private bool hasSpeed;
    private bool hasRunBool;
    private bool hasRunTrigger;
    private bool parametersResolved;
    private bool runTriggerLatched;
    private readonly System.Collections.Generic.HashSet<string> warnedMissingParameters = new();

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        patrol = GetComponent<PatrolBehavior>();
        networkAnimator = GetComponent<NetworkAnimator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    public void Tick(Enemy enemy)
    {
        if (animator == null || enemy == null || !enemy.IsServer)
            return;

        EnsureParameters();

        float speed = 0f;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
            speed = agent.velocity.magnitude;
        else if (patrol != null && patrol.Mode == PatrolMode.Rotation && enemy.CurrentState == EnemyState.Patrol)
            speed = 0f;

        if (hasSpeed)
            animator.SetFloat(speedParameter, speed);

        bool running = enemy.CurrentState == EnemyState.Chase
            || enemy.CurrentState == EnemyState.RaiseAlarm
            || enemy.CurrentState == EnemyState.ReportToGuard;

        if (hasRunBool)
            animator.SetBool(runParameter, running);
        else if (hasRunTrigger)
        {
            if (running && !runTriggerLatched)
            {
                SetAnimatorTrigger(runParameter);
                runTriggerLatched = true;
            }
            else if (!running)
                runTriggerLatched = false;
        }
    }

    public void PlayAttack()
    {
        PlayTrigger(attackParameter);
    }

    public void PlayTrigger(string triggerName)
    {
        if (animator == null || string.IsNullOrEmpty(triggerName))
            return;

        if (!HasParameter(triggerName, AnimatorControllerParameterType.Trigger))
        {
            WarnMissingParameterOnce("trigger", triggerName);
            return;
        }

        SetAnimatorTrigger(triggerName);
    }

    private void SetAnimatorTrigger(string triggerName)
    {
        if (networkAnimator != null && networkAnimator.IsSpawned)
        {
            networkAnimator.SetTrigger(triggerName);
            return;
        }

        if (animator != null)
            animator.SetTrigger(triggerName);
    }

    public void SetBool(string boolName, bool value)
    {
        if (animator == null || string.IsNullOrEmpty(boolName))
            return;

        if (!HasParameter(boolName, AnimatorControllerParameterType.Bool))
        {
            WarnMissingParameterOnce("bool", boolName);
            return;
        }

        animator.SetBool(boolName, value);
    }

    private void WarnMissingParameterOnce(string kind, string parameterName)
    {
        if (!warnedMissingParameters.Add($"{kind}:{parameterName}"))
            return;

        Debug.LogWarning($"[{nameof(EnemyAnimationDriver)}] '{name}' animator has no {kind} '{parameterName}'; animation will be skipped.");
    }

    private void EnsureParameters()
    {
        if (parametersResolved || animator == null)
            return;

        parametersResolved = true;
        hasSpeed = HasParameter(speedParameter, AnimatorControllerParameterType.Float);
        hasRunBool = HasParameter(runParameter, AnimatorControllerParameterType.Bool);
        hasRunTrigger = HasParameter(runParameter, AnimatorControllerParameterType.Trigger);

        if (!hasSpeed && !loggedMissingSpeed && !string.IsNullOrEmpty(speedParameter))
        {
            Debug.LogWarning($"[{nameof(EnemyAnimationDriver)}] '{name}' animator has no float '{speedParameter}'. Speed sync skipped.");
            loggedMissingSpeed = true;
        }

        if (!hasRunBool && !hasRunTrigger && !loggedMissingRun && !string.IsNullOrEmpty(runParameter))
        {
            Debug.LogWarning($"[{nameof(EnemyAnimationDriver)}] '{name}' animator has no bool/trigger '{runParameter}'. Run sync skipped.");
            loggedMissingRun = true;
        }
    }

    private bool HasParameter(string parameterName, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrEmpty(parameterName))
            return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].type == type && parameters[i].name == parameterName)
                return true;
        }

        return false;
    }
}
