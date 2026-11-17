using UnityEngine;

public class ReceiveReportStateHandler : IEnemyStateHandler
{
    private Enemy reporter;
    private Vector3 detectionPoint;
    private ulong reportedClientId;
    private float remaining;
    private bool restoreAgentRotation;

    public void Enter(Enemy enemy, object context)
    {
        if (context is not ReceiveReportContext report)
        {
            Debug.LogError($"[{nameof(ReceiveReportStateHandler)}] '{enemy.name}' entered ReceiveReport without context.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        reporter = report.Reporter;
        detectionPoint = report.DetectionPoint;
        reportedClientId = report.ClientId;
        remaining = Mathf.Max(0.1f, report.TalkDuration);

        enemy.Patrol.StopPatrol();
        enemy.Movement.StopMoving();

        restoreAgentRotation = enemy.Agent != null && enemy.Agent.enabled && enemy.Agent.updateRotation;
        if (restoreAgentRotation)
            enemy.Agent.updateRotation = false;
    }

    public void Tick(Enemy enemy)
    {
        if (enemy.Detection != null
            && enemy.Detection.TryDetectPlayer(out ulong detectedId, out Vector3 playerPosition)
            && EnemyReaction.TryReactToSight(enemy, detectedId, playerPosition))
        {
            ReleaseReporter();
            return;
        }

        if (reporter != null)
            Face(enemy.transform, reporter.transform.position, 360f);

        remaining -= Time.deltaTime;
        if (remaining > 0f)
            return;

        Enemy pendingReporter = reporter;
        Vector3 point = detectionPoint;
        reporter = null;

        if (pendingReporter != null && pendingReporter.CurrentState == EnemyState.ReportToGuard)
            pendingReporter.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);

        if (enemy.Investigate != null)
            enemy.ChangeState(EnemyState.Investigate, point);
        else
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public void Exit(Enemy enemy)
    {
        if (restoreAgentRotation && enemy.Agent != null)
            enemy.Agent.updateRotation = true;

        restoreAgentRotation = false;
        ReleaseReporter();
    }

    private void ReleaseReporter()
    {
        if (reporter != null && reporter.CurrentState == EnemyState.ReportToGuard)
            reporter.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);

        reporter = null;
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
