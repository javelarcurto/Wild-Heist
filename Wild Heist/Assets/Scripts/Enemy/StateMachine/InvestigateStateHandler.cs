using UnityEngine;

public class InvestigateStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        if (enemy.Investigate == null || enemy.Hearing == null)
        {
            Debug.LogError($"[{nameof(InvestigateStateHandler)}] '{enemy.name}' entered Investigate without {nameof(InvestigateBehavior)} and {nameof(NoiseHearing)}.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        if (context is not Vector3 sourcePosition)
        {
            Debug.LogError($"[{nameof(InvestigateStateHandler)}] '{enemy.name}' entered Investigate without a source position.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        enemy.Hearing.Freeze();

        if (!enemy.Investigate.Begin(sourcePosition))
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public void Tick(Enemy enemy)
    {
        if (enemy.Detection != null
            && enemy.Detection.TryDetectPlayer(out ulong clientId, out _)
            && EnemyReaction.TryReact(enemy, clientId))
            return;

        if (enemy.Investigate.Tick(Time.deltaTime) == InvestigateTickResult.Finished)
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Investigate?.Stop();
        enemy.Hearing?.ResetNoise();
    }
}
