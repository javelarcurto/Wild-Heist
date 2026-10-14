using UnityEngine;

public class PlayerInfiltrator : MonoBehaviour
{
    public static bool IsInfiltrator(GameObject candidate)
    {
        return candidate != null && candidate.TryGetComponent<PlayerInfiltrator>(out _);
    }
}
