using UnityEngine;

public class SpottingStateHandler : IEnemyStateHandler
{
    private SpottingContext spotting;
    private float progress;
    private bool restoreAgentRotation;

    public void Enter(Enemy enemy, object context)
    {
        if (context is not SpottingContext spottingContext || enemy.SightConfirm == null || enemy.Detection == null)
        {
            Debug.LogError($"[{nameof(SpottingStateHandler)}] '{enemy.name}' entered Spotting without {nameof(SpottingContext)} or {nameof(SightConfirmBehavior)}.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        spotting = spottingContext;
        progress = 0f;

        enemy.Patrol.StopPatrol();
        enemy.Movement.StopMoving();

        restoreAgentRotation = enemy.Agent != null && enemy.Agent.enabled && enemy.Agent.updateRotation;
        if (restoreAgentRotation)
            enemy.Agent.updateRotation = false;

        enemy.Detection.HoldRadiusRestore();
        enemy.SightConfirm.BeginSpotting();
    }

    public void Tick(Enemy enemy)
    {
        if (!enemy.Detection.TryFindVisibleClient(spotting.TargetClientId, enemy.Detection.DetectionRadius, spotting.Filter, out Vector3 targetPosition))
        {
            ReturnToOrigin(enemy);
            return;
        }

        FaceTowards(enemy, targetPosition);

        progress = Mathf.Min(1f, progress + Time.deltaTime / enemy.SightConfirm.ConfirmDuration);
        enemy.SightConfirm.SetProgress(progress);

        float secondaryRadius = progress * enemy.Detection.DetectionRadius;
        if (!enemy.Detection.TryFindVisibleClient(spotting.TargetClientId, secondaryRadius, spotting.Filter, out Vector3 confirmedPosition))
            return;

        enemy.SightConfirm.AnnounceConfirmed();
        bool reacted = EnemyReaction.TryReactToSight(enemy, spotting.TargetClientId, confirmedPosition);
        if (!reacted || enemy.CurrentState == EnemyState.Spotting)
            ReturnToOrigin(enemy);
    }

    public void Exit(Enemy enemy)
    {
        if (restoreAgentRotation && enemy.Agent != null)
            enemy.Agent.updateRotation = true;

        restoreAgentRotation = false;
        enemy.SightConfirm?.EndSpotting();
        enemy.Detection?.ReleaseRadiusRestore();
        enemy.Movement?.StopMoving();
    }

    private void ReturnToOrigin(Enemy enemy)
    {
        enemy.ChangeState(spotting.ReturnState, spotting.ReturnContext);
    }

    private static void FaceTowards(Enemy enemy, Vector3 worldTarget)
    {
        Vector3 toTarget = worldTarget - enemy.transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f)
            return;

        Quaternion target = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
        enemy.transform.rotation = Quaternion.RotateTowards(
            enemy.transform.rotation,
            target,
            enemy.SightConfirm.TurnSpeed * Time.deltaTime);
    }
}
