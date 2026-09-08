using UnityEngine;

public class AlarmStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        Debug.Log($"[{nameof(AlarmStateHandler)}] Game over: alarm triggered on '{enemy.name}'.");
    }

    public void Tick(Enemy enemy)
    {
    }

    public void Exit(Enemy enemy)
    {
    }
}
