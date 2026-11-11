using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>Server: one per gameplay scene; sends nearest dispatchable guard to Investigate at a world position.</summary>
public class GuardDispatchSystem : NetworkBehaviour
{
    public static GuardDispatchSystem Instance { get; private set; }

    private static readonly List<Enemy> registeredGuards = new();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError($"[{nameof(GuardDispatchSystem)}] Duplicate instance on '{name}'. Keep one per gameplay scene.");
            return;
        }

        Instance = this;
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        base.OnDestroy();
    }

    public static void RegisterGuard(Enemy guard)
    {
        if (guard == null || registeredGuards.Contains(guard))
            return;

        registeredGuards.Add(guard);
    }

    public static void UnregisterGuard(Enemy guard)
    {
        registeredGuards.Remove(guard);
        registeredGuards.RemoveAll(e => e == null);
    }

    public static bool TryDispatchNearest(Vector3 worldPosition, out Enemy guard)
    {
        guard = null;

        if (Instance == null || !Instance.IsServer)
            return false;

        float bestSqr = float.MaxValue;

        for (int i = registeredGuards.Count - 1; i >= 0; i--)
        {
            Enemy candidate = registeredGuards[i];
            if (candidate == null || !candidate.IsSpawned || candidate.IsDisabled)
            {
                registeredGuards.RemoveAt(i);
                continue;
            }

            if (candidate.Investigate == null)
                continue;

            if (candidate.CurrentState != EnemyState.Patrol && candidate.CurrentState != EnemyState.Investigate)
                continue;

            Vector3 delta = candidate.transform.position - worldPosition;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr >= bestSqr)
                continue;

            bestSqr = sqr;
            guard = candidate;
        }

        if (guard == null)
            return false;

        guard.ChangeState(EnemyState.Investigate, worldPosition);
        return true;
    }
}
