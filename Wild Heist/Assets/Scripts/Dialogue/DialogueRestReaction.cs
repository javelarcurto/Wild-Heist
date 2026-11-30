using UnityEngine;

/// <summary>Server hook for dialogue UnityEvents: queue rest/wake when Talk ends (rest can only enter from Patrol).</summary>
[RequireComponent(typeof(NpcDialogue))]
public class DialogueRestReaction : MonoBehaviour
{
    [SerializeField] private NpcDialogue dialogue;
    [SerializeField] private EnemyRestController rest;

    private void Awake()
    {
        if (dialogue == null)
            dialogue = GetComponent<NpcDialogue>();

        if (rest == null)
            rest = GetComponent<EnemyRestController>();

        if (dialogue == null)
            Debug.LogError($"[{nameof(DialogueRestReaction)}] '{name}' needs a {nameof(NpcDialogue)}.");

        if (rest == null)
            Debug.LogError($"[{nameof(DialogueRestReaction)}] '{name}' needs an {nameof(EnemyRestController)}.");
    }

    public void RestWhenTalkEnds()
    {
        if (dialogue == null)
            return;

        dialogue.QueueRestWhenTalkEndsServer();
    }

    public void WakeWhenTalkEnds()
    {
        if (dialogue == null)
            return;

        dialogue.QueueWakeWhenTalkEndsServer();
    }

    public void WakeNow()
    {
        if (rest == null)
            return;

        rest.SetRestingServer(false);
    }
}
