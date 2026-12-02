public readonly struct SpottingContext
{
    public readonly ulong TargetClientId;
    public readonly PlayerDetectionFilter Filter;
    public readonly EnemyState ReturnState;
    public readonly object ReturnContext;

    public SpottingContext(ulong targetClientId, PlayerDetectionFilter filter, EnemyState returnState, object returnContext)
    {
        TargetClientId = targetClientId;
        Filter = filter;
        ReturnState = returnState;
        ReturnContext = returnContext;
    }
}
