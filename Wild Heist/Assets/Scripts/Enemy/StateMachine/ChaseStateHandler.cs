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
                enemy.ChangeState(EnemyState.Patrol);
                break;
            case ChaseTickResult.Caught:
                RequestDefeatTransition(enemy);
                break;
            case ChaseTickResult.Continue:
                break;
        }
    }

    public void Exit(Enemy enemy)
    {
        enemy.Chase?.StopChase();
    }

    private static void RequestDefeatTransition(Enemy enemy)
    {
        if (NpcDefeatTransition.Instance == null)
        {
            Debug.LogError($"[{nameof(ChaseStateHandler)}] '{enemy.name}' caught a player but no {nameof(NpcDefeatTransition)} is in the scene. Add one and assign LobbyData.");
            return;
        }

        NpcDefeatTransition.Instance.TriggerDefeat($"caught by '{enemy.name}'");
    }
}
