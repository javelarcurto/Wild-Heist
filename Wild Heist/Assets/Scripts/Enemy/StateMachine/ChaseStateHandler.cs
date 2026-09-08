using UnityEngine;

public class ChaseStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        Debug.Log($"[{nameof(ChaseStateHandler)}] Game over: player detected (chase) on '{enemy.name}'.");
    }

    public void Tick(Enemy enemy)
    {
    }

    public void Exit(Enemy enemy)
    {
    }
}
