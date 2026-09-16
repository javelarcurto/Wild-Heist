using UnityEngine;

public class AlarmBehavior : MonoBehaviour
{
    public void Trigger()
    {
        Debug.Log($"[{nameof(AlarmBehavior)}] Game over: alarm triggered on '{name}'.");
        RequestDefeatTransition($"alarm on '{name}'");
    }

    private static void RequestDefeatTransition(string reason)
    {
        if (NpcDefeatTransition.Instance == null)
        {
            Debug.LogError($"[{nameof(AlarmBehavior)}] No {nameof(NpcDefeatTransition)} in the scene. Add one and assign LobbyData.");
            return;
        }

        NpcDefeatTransition.Instance.TriggerDefeat(reason);
    }
}
