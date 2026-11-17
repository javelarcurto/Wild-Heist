using UnityEngine;

public class ChaseStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        if (enemy.Chase == null)
        {
            Debug.LogError($"[{nameof(ChaseStateHandler)}] '{enemy.name}' entered Chase without a {nameof(ChaseBehavior)}.");
            enemy.ChangeState(EnemyState.Patrol);
            return;
        }

        if (context is ulong clientId)
        {
            if (enemy.HasAssignedPost && PrisonSystem.Instance != null)
            {
                enemy.Chase.StartChase(
                    clientId,
                    enemy.AssignedPost.transform.position,
                    PrisonSystem.Instance.LeashDistance);
                return;
            }

            enemy.Chase.StartChase(clientId);
            return;
        }

        Debug.LogError($"[{nameof(ChaseStateHandler)}] '{enemy.name}' entered Chase without a target client id.");
        enemy.ChangeState(EnemyState.Patrol);
    }

    public void Tick(Enemy enemy)
    {
        if (enemy.Chase == null)
        {
            Debug.LogError($"[{nameof(ChaseStateHandler)}] '{enemy.name}' is in Chase without a {nameof(ChaseBehavior)}.");
            enemy.ChangeState(EnemyState.Patrol);
            return;
        }

        ChaseTickResult result = enemy.Chase.TickChase();

        switch (result)
        {
            case ChaseTickResult.LostTarget:
                if (enemy.HasAssignedPost && NpcArchetypeRules.AssignsToCage(enemy.Archetype))
                    enemy.ChangeState(EnemyState.CagePatrol);
                else
                    enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
                break;
            case ChaseTickResult.Caught:
                enemy.AnimationDriver?.PlayAttack();
                RequestImprison(enemy);
                break;
            case ChaseTickResult.Continue:
                break;
        }
    }

    public void Exit(Enemy enemy)
    {
        enemy.Chase?.StopChase();
    }

    private static void RequestImprison(Enemy enemy)
    {
        if (PrisonSystem.Instance == null)
        {
            Debug.LogError($"[{nameof(ChaseStateHandler)}] '{enemy.name}' caught a player but no {nameof(PrisonSystem)} is in the scene. Add one and assign the cage prefab.");
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
            return;
        }

        ulong targetClientId = enemy.Chase.TargetClientId;
        if (!PrisonSystem.Instance.Imprison(enemy, targetClientId))
            enemy.ChangeState(EnemyState.Patrol, PatrolEntry.Resume);
    }
}
