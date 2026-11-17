using UnityEngine;

public class ReportToGuardStateHandler : IEnemyStateHandler
{
    private Enemy targetGuard;
    private Vector3 detectionPoint;
    private ulong reportedClientId;
    private float elapsed;
    private float repathTimer;
    private bool handedOff;

    public void Enter(Enemy enemy, object context)
    {
        if (enemy.GuardReport == null || context is not GuardReportContext report)
        {
            Debug.LogError($"[{nameof(ReportToGuardStateHandler)}] '{enemy.name}' entered ReportToGuard without context.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        if (enemy.GuardReport.IsOnCooldown)
        {
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        targetGuard = report.Guard;
        detectionPoint = report.DetectionPoint;
        reportedClientId = report.ClientId;
        elapsed = 0f;
        repathTimer = 0f;
        handedOff = false;

        enemy.Patrol.StopPatrol();
        WalkTowardGuard(enemy);
    }

    public void Tick(Enemy enemy)
    {
        if (handedOff)
        {
            if (targetGuard != null)
                Face(enemy.transform, targetGuard.transform.position, 360f);
            return;
        }

        elapsed += Time.deltaTime;
        if (elapsed >= enemy.GuardReport.ReportTimeout)
        {
            FinishWithoutHandoff(enemy);
            return;
        }

        if (!IsGuardAvailable(targetGuard) || !TryPickGuard(enemy, out Enemy nextGuard))
        {
            FinishWithoutHandoff(enemy);
            return;
        }

        if (nextGuard != targetGuard)
        {
            targetGuard = nextGuard;
            WalkTowardGuard(enemy);
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
            WalkTowardGuard(enemy);

        float talkDistance = enemy.GuardReport.TalkDistance;
        Vector3 delta = targetGuard.transform.position - enemy.transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > talkDistance * talkDistance)
            return;

        enemy.Movement.StopMoving();
        Face(enemy.transform, targetGuard.transform.position, 360f);

        handedOff = true;
        targetGuard.ChangeState(
            EnemyState.ReceiveReport,
            new ReceiveReportContext(enemy, detectionPoint, reportedClientId, enemy.GuardReport.TalkDuration));

        if (!string.IsNullOrEmpty(enemy.GuardReport.TalkAnimationTrigger))
            enemy.AnimationDriver?.PlayTrigger(enemy.GuardReport.TalkAnimationTrigger);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Movement.StopMoving();
        enemy.GuardReport?.MarkReportEnded();
        targetGuard = null;
        handedOff = false;
    }

    private void FinishWithoutHandoff(Enemy enemy)
    {
        enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    private void WalkTowardGuard(Enemy enemy)
    {
        if (targetGuard == null)
            return;

        enemy.Movement.Walk(targetGuard.transform.position, enemy.GuardReport.ReportSpeed);
        repathTimer = enemy.GuardReport.RepathInterval;
    }

    private static bool TryPickGuard(Enemy reporter, out Enemy guard)
    {
        return GuardDispatchSystem.TryFindNearestReceiver(reporter.transform.position, reporter, out guard);
    }

    private static bool IsGuardAvailable(Enemy guard)
    {
        if (guard == null || !guard.IsSpawned || guard.IsDisabled)
            return false;

        if (guard.Rest != null && guard.Rest.SuppressesDispatch)
            return false;

        EnemyState state = guard.CurrentState;
        return state == EnemyState.Patrol
            || state == EnemyState.Investigate
            || state == EnemyState.ReceiveReport;
    }

    private static void Face(Transform self, Vector3 worldTarget, float degreesPerSecond)
    {
        Vector3 to = worldTarget - self.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f)
            return;

        Quaternion target = Quaternion.LookRotation(to.normalized, Vector3.up);
        self.rotation = Quaternion.RotateTowards(self.rotation, target, degreesPerSecond * Time.deltaTime);
    }
}
