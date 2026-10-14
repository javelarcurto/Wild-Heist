using UnityEngine;

/// <summary>
/// Server: decide se um jogador visto deve disparar reação do NPC. Reage só se o jogador estiver suspeito;
/// a regra de área (Trespassing para não-Infiltrado em área restrita) mora no PlayerSuspicion.
/// </summary>
public static class DetectionRules
{
    private static bool hasLoggedMissingSuspicion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasLoggedMissingSuspicion = false;
    }

    public static bool ShouldReact(GameObject player)
    {
        if (player.TryGetComponent(out PlayerSuspicion suspicion))
            return suspicion.IsSuspiciousServer;

        if (!hasLoggedMissingSuspicion)
        {
            Debug.LogError($"[{nameof(DetectionRules)}] Player '{player.name}' has no {nameof(PlayerSuspicion)}. Treating as suspicious.");
            hasLoggedMissingSuspicion = true;
        }

        return true;
    }
}
