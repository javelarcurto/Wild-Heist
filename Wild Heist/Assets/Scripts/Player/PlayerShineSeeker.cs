using UnityEngine;

public class PlayerShineSeeker : MonoBehaviour
{
    public static bool IsShineSeeker(GameObject candidate)
    {
        return candidate != null && candidate.TryGetComponent<PlayerShineSeeker>(out _);
    }
}
