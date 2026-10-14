using UnityEngine;
using UnityEngine.AI;

public enum GameAreaType
{
    Common = 0,
    Restricted = 1
}

/// <summary>Classifica um ponto pela área do polígono de NavMesh mais próximo (Walkable = comum, Restricted = restrita).</summary>
public static class GameArea
{
    public const string RestrictedAreaName = "Restricted";
    private const float SampleRadius = 2f;

    private static int restrictedAreaMask = -1;
    private static bool hasLoggedMissingArea;
    private static bool hasLoggedSampleFailure;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        restrictedAreaMask = -1;
        hasLoggedMissingArea = false;
        hasLoggedSampleFailure = false;
    }

    public static bool IsRestricted(Vector3 position)
    {
        return Sample(position) == GameAreaType.Restricted;
    }

    public static GameAreaType Sample(Vector3 position)
    {
        int mask = ResolveRestrictedMask();
        if (mask == 0)
            return GameAreaType.Restricted;

        if (!NavMesh.SamplePosition(position, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas))
        {
            if (!hasLoggedSampleFailure)
            {
                Debug.LogError($"[{nameof(GameArea)}] No NavMesh within {SampleRadius} m of {position}. Treating as restricted. Bake the NavMesh over every playable floor.");
                hasLoggedSampleFailure = true;
            }

            return GameAreaType.Restricted;
        }

        return (hit.mask & mask) != 0 ? GameAreaType.Restricted : GameAreaType.Common;
    }

    private static int ResolveRestrictedMask()
    {
        if (restrictedAreaMask >= 0)
            return restrictedAreaMask;

        int areaIndex = NavMesh.GetAreaFromName(RestrictedAreaName);
        if (areaIndex < 0)
        {
            if (!hasLoggedMissingArea)
            {
                Debug.LogError($"[{nameof(GameArea)}] NavMesh area '{RestrictedAreaName}' is not defined. Add it in Navigation → Areas. Treating everything as restricted.");
                hasLoggedMissingArea = true;
            }

            return 0;
        }

        restrictedAreaMask = 1 << areaIndex;
        return restrictedAreaMask;
    }
}
