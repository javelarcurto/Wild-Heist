using UnityEngine;

public class CagePatrolStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        if (enemy.AssignedPost == null || enemy.AssignedPost.PatrolPath == null)
        {
            Debug.LogError($"[{nameof(CagePatrolStateHandler)}] '{enemy.name}' entered CagePatrol without an assigned cage path.");
            enemy.ClearAssignedPost();
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        enemy.Patrol.BeginTemporaryPatrol(enemy.AssignedPost.PatrolPath);
    }

    public void Tick(Enemy enemy)
    {
        enemy.Patrol.TickPatrol(Time.deltaTime);

        if (enemy.Detection == null)
            return;

        if (!enemy.Detection.TryDetectPlayer(out ulong clientId, out _))
            return;

        if (enemy.Chase == null)
            return;

        EnemyReaction.TryBeginSpotting(enemy, clientId, PlayerDetectionFilter.Standard);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Patrol.StopPatrol();
    }
}
