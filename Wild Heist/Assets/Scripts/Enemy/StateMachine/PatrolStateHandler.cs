public class PatrolStateHandler : IEnemyStateHandler
{
    public void Enter(Enemy enemy, object context)
    {
        enemy.Patrol.StartPatrol();
    }

    public void Tick(Enemy enemy)
    {
        enemy.Patrol.TickPatrol(UnityEngine.Time.deltaTime);
    }

    public void Exit(Enemy enemy)
    {
        enemy.Patrol.StopPatrol();
    }
}
