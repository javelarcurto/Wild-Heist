using System.Collections.Generic;
using UnityEngine;

public class InvestigateStateHandler : IEnemyStateHandler
{
    private readonly HashSet<ulong> spottedClientIds = new();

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
        if (enemy.Detection != null)
        {
            enemy.Detection.RefreshInvestigateSpotters(enemy, spottedClientIds);

            if (enemy.Detection.TryDetectPlayer(out ulong clientId, out Vector3 playerPosition, PlayerDetectionFilter.Alerted)
                && EnemyReaction.TryReactToSight(enemy, clientId, playerPosition))
                return;
        }

        if (enemy.Investigate.Tick(Time.deltaTime) == InvestigateTickResult.Finished)
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Detection?.ClearInvestigateSpotters(enemy, spottedClientIds);
        enemy.Investigate?.Stop();
        enemy.Hearing?.ResetNoise();
    }
}
