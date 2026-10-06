using UnityEngine;

public class PlayerHacker : MonoBehaviour
{
    public static bool IsHacker(GameObject candidate)
    {
        return candidate != null && candidate.TryGetComponent<PlayerHacker>(out _);
    }
}
