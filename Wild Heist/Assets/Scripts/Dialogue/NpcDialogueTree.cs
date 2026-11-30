using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NpcDialogueTree", menuName = "Wild Heist/NPC Dialogue Tree")]
public class NpcDialogueTree : ScriptableObject
{
    public enum TreeNodeKind
    {
        Question,
        Ending
    }

    public enum EndingOutcome
    {
        AllowRetry,
        LockSpecial
    }

    [Serializable]
    public struct TreeChoice
    {
        [TextArea(2, 4)] public string parrotLine;
        public int patienceDelta;
        public string eventId;
        public string nextNodeId;
    }

    [Serializable]
    public struct TreeNode
    {
        public string nodeId;
        public TreeNodeKind kind;
        [TextArea(2, 5)] public string guardLine;
        [Min(0.5f)] public float responseSeconds;
        public TreeChoice[] choices;
        [Min(0.1f)] public float replySeconds;
        public string eventId;
        public EndingOutcome outcome;
        public bool pissedAfter;
    }

    [SerializeField] private string entryNodeId = "entry";
    [SerializeField] private TreeNode[] nodes = Array.Empty<TreeNode>();

    public string EntryNodeId => entryNodeId;
    public int NodeCount => nodes != null ? nodes.Length : 0;

    public bool TryGetNode(string nodeId, out TreeNode node)
    {
        node = default;
        if (nodes == null || string.IsNullOrEmpty(nodeId))
            return false;

        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].nodeId == nodeId)
            {
                node = nodes[i];
                return true;
            }
        }

        return false;
    }

    public bool TryGetEntryNode(out TreeNode node) => TryGetNode(entryNodeId, out node);

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (nodes == null)
            nodes = Array.Empty<TreeNode>();

        var ids = new HashSet<string>();
        for (int i = 0; i < nodes.Length; i++)
        {
            TreeNode node = nodes[i];
            if (string.IsNullOrEmpty(node.nodeId))
            {
                Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' node {i} has an empty nodeId.", this);
                continue;
            }

            if (!ids.Add(node.nodeId))
                Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' duplicate nodeId '{node.nodeId}'.", this);

            if (node.kind == TreeNodeKind.Question)
            {
                if (node.choices == null || node.choices.Length != 4)
                    Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' question '{node.nodeId}' must have exactly 4 choices.", this);
                else
                {
                    for (int c = 0; c < node.choices.Length; c++)
                    {
                        string next = node.choices[c].nextNodeId;
                        if (string.IsNullOrEmpty(next))
                            Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' '{node.nodeId}' choice {c} has no nextNodeId.", this);
                    }
                }

                if (node.responseSeconds < 0.5f)
                    node.responseSeconds = 0.5f;
            }
            else if (node.choices != null && node.choices.Length > 0)
            {
                Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' ending '{node.nodeId}' should have no choices.", this);
            }

            if (node.replySeconds < 0.1f)
                node.replySeconds = 0.1f;

            nodes[i] = node;
        }

        if (!string.IsNullOrEmpty(entryNodeId) && !ids.Contains(entryNodeId))
            Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' entryNodeId '{entryNodeId}' was not found.", this);

        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].kind != TreeNodeKind.Question || nodes[i].choices == null)
                continue;

            for (int c = 0; c < nodes[i].choices.Length; c++)
            {
                string next = nodes[i].choices[c].nextNodeId;
                if (!string.IsNullOrEmpty(next) && !ids.Contains(next))
                    Debug.LogWarning($"[{nameof(NpcDialogueTree)}] '{name}' '{nodes[i].nodeId}' choice {c} points to missing '{next}'.", this);
            }
        }
    }
#endif
}
