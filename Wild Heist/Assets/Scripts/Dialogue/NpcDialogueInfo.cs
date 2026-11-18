using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DisguiseDialogueBranch
{
    [Tooltip("Definição do disfarce que ativa este conjunto de falas.")]
    [SerializeField] private DisguiseDefinition disguiseDefinition;
    [Tooltip("Ou ID direto do disfarce caso não use asset.")]
    [SerializeField] private int disguiseIdOverride = 0;

    [Tooltip("Informação Crucial: falas-chave deste disfarce, em ordem.")]
    [TextArea(2, 5)]
    [SerializeField] private string[] crucialInfo = new string[0];

    [Tooltip("Diálogo Comum: pool sorteada deste disfarce.")]
    [TextArea(2, 5)]
    [SerializeField] private string[] commonDialogue = new string[0];

    public int DisguiseId => disguiseDefinition != null ? disguiseDefinition.DisguiseId : disguiseIdOverride;
    public int CrucialCount => crucialInfo != null ? crucialInfo.Length : 0;
    public int CommonCount => commonDialogue != null ? commonDialogue.Length : 0;
    public bool HasAnyLine => CrucialCount > 0 || CommonCount > 0;

    public string GetCrucial(int index) => crucialInfo[index];
    public string GetCommon(int index) => commonDialogue[index];
}

[CreateAssetMenu(fileName = "NpcDialogueInfo", menuName = "Wild Heist/NPC Dialogue Info")]
public class NpcDialogueInfo : ScriptableObject
{
    public enum SpecialMode
    {
        Simple,
        Branching
    }

    [Serializable]
    public struct TimedLine
    {
        [TextArea(2, 5)] public string text;
        [Min(0.1f)] public float seconds;
    }

    [Serializable]
    public struct StallEntry
    {
        [TextArea(2, 4)] public string parrotLine;
        [TextArea(2, 4)] public string guardReply;
        [Min(0.1f)] public float replySeconds;
        public int patienceDelta;
    }

    [Serializable]
    public struct StallTier
    {
        public StallEntry[] entries;
    }

    [Serializable]
    public struct SpecialOption
    {
        public string optionId;
        public SpecialMode mode;
        [TextArea(2, 4)] public string parrotLine;
        [TextArea(2, 4)] public string guardReply;
        [Min(0.1f)] public float replySeconds;
        public int patienceDelta;
        public string eventId;
        public bool lockAfterUse;
        public NpcDialogueTree tree;
    }

    [Serializable]
    public struct DisguiseDialogueSet
    {
        public DisguiseDefinition disguise;
        public SpecialOption optionA;
        public SpecialOption optionB;
    }

    [SerializeField] private string npcName = "Guard";

    [Header("Diálogos Sequenciais")]
    [Tooltip("Informação Crucial: falas-chave padrão, em ordem.")]
    [TextArea(2, 5)]
    [SerializeField] private string[] crucialInfo = new string[0];

    [Tooltip("Diálogo Comum: pool sorteada padrão.")]
    [TextArea(2, 5)]
    [SerializeField] private string[] commonDialogue = { "E não me estressa!" };

    [Header("Falas por Disfarce")]
    [SerializeField] private List<DisguiseDialogueBranch> disguiseBranches = new List<DisguiseDialogueBranch>();

    [Header("Sem Disfarce (Opcional)")]
    [Tooltip("Falas quando o Papagaio está sem nenhum disfarce (se vazio, usa as falas padrão acima).")]
    [TextArea(2, 5)]
    [SerializeField] private string[] undisguisedDialogue = new string[0];

    [Header("Conversation (Interactive)")]
    [SerializeField] private TimedLine[] openingLines =
    {
        new TimedLine { text = "Move along.", seconds = 8f },
        new TimedLine { text = "You lost?", seconds = 8f }
    };

    [SerializeField] private StallTier[] stallTiers = CreateDefaultStallTiers();

    [SerializeField] private TimedLine[] breakLines =
    {
        new TimedLine { text = "That's it. You're coming with me.", seconds = 2f }
    };

    [SerializeField] private TimedLine[] silenceReplies =
    {
        new TimedLine { text = "Suit yourself.", seconds = 1.5f },
        new TimedLine { text = "I'm done talking.", seconds = 1.5f }
    };

    [SerializeField] private DisguiseDialogueSet[] disguiseSets = Array.Empty<DisguiseDialogueSet>();

    public string NpcName => npcName;
    public int CrucialCount => crucialInfo != null ? crucialInfo.Length : 0;
    public int CommonCount => commonDialogue != null ? commonDialogue.Length : 0;
    public int UndisguisedCount => undisguisedDialogue != null ? undisguisedDialogue.Length : 0;
    public int DisguiseBranchCount => disguiseBranches != null ? disguiseBranches.Count : 0;

    public int OpeningCount => openingLines != null ? openingLines.Length : 0;
    public int StallTierCount => stallTiers != null ? stallTiers.Length : 0;
    public int BreakLineCount => breakLines != null ? breakLines.Length : 0;
    public int SilenceReplyCount => silenceReplies != null ? silenceReplies.Length : 0;
    public int DisguiseSetCount => disguiseSets != null ? disguiseSets.Length : 0;

    public bool HasAnyLine =>
        CrucialCount > 0
        || CommonCount > 0
        || HasAnyDisguiseBranchLine()
        || OpeningCount > 0
        || HasAnyStallEntry()
        || SilenceReplyCount > 0
        || BreakLineCount > 0;

    public string GetCrucial(int index) => crucialInfo[index];
    public string GetCommon(int index) => commonDialogue[index];
    public string GetUndisguised(int index) => undisguisedDialogue[index];

    public TimedLine GetOpeningLine(int index) => openingLines[index];
    public TimedLine GetBreakLine(int index) => breakLines[index];
    public TimedLine GetSilenceReply(int index) => silenceReplies[index];
    public DisguiseDialogueSet GetDisguiseSet(int index) => disguiseSets[index];

    public bool TryGetBranch(int disguiseId, out DisguiseDialogueBranch branch)
    {
        branch = null;
        if (disguiseId <= 0 || disguiseBranches == null)
            return false;

        for (int i = 0; i < disguiseBranches.Count; i++)
        {
            DisguiseDialogueBranch b = disguiseBranches[i];
            if (b != null && b.DisguiseId == disguiseId && b.HasAnyLine)
            {
                branch = b;
                return true;
            }
        }

        return false;
    }

    private bool HasAnyDisguiseBranchLine()
    {
        if (disguiseBranches == null)
            return false;

        for (int i = 0; i < disguiseBranches.Count; i++)
        {
            if (disguiseBranches[i] != null && disguiseBranches[i].HasAnyLine)
                return true;
        }

        return false;
    }

    public bool TryGetStallTier(int patience, out StallTier tier)
    {
        tier = default;
        if (stallTiers == null || stallTiers.Length == 0)
            return false;

        int index = Mathf.Clamp(patience, 0, stallTiers.Length - 1);
        tier = stallTiers[index];
        return tier.entries != null && tier.entries.Length > 0;
    }

    public bool TryGetDisguiseSet(DisguiseDefinition disguise, out DisguiseDialogueSet set)
    {
        set = default;
        if (disguiseSets == null || disguise == null)
            return false;

        for (int i = 0; i < disguiseSets.Length; i++)
        {
            if (disguiseSets[i].disguise == disguise)
            {
                set = disguiseSets[i];
                return true;
            }
        }

        return false;
    }

    public bool TryGetDisguiseSetByItemId(int itemId, out DisguiseDialogueSet set)
    {
        set = default;
        if (disguiseSets == null || itemId <= 0)
            return false;

        for (int i = 0; i < disguiseSets.Length; i++)
        {
            DisguiseDefinition disguise = disguiseSets[i].disguise;
            if (disguise != null)
            {
                if (disguise.ItemId == itemId || disguise.DisguiseId == itemId)
                {
                    set = disguiseSets[i];
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasAnyStallEntry()
    {
        if (stallTiers == null)
            return false;

        for (int i = 0; i < stallTiers.Length; i++)
        {
            if (stallTiers[i].entries != null && stallTiers[i].entries.Length > 0)
                return true;
        }

        return false;
    }

    private static StallTier[] CreateDefaultStallTiers()
    {
        return new[]
        {
            new StallTier
            {
                entries = new[]
                {
                    new StallEntry
                    {
                        parrotLine = "Just a moment.",
                        guardReply = "Make it quick.",
                        replySeconds = 1.5f,
                        patienceDelta = 1
                    },
                    new StallEntry
                    {
                        parrotLine = "Where is the washroom?",
                        guardReply = "Down the hall. Don't wander.",
                        replySeconds = 1.5f,
                        patienceDelta = 1
                    }
                }
            },
            new StallTier
            {
                entries = new[]
                {
                    new StallEntry
                    {
                        parrotLine = "One more question.",
                        guardReply = "You're pushing it.",
                        replySeconds = 1.5f,
                        patienceDelta = 1
                    }
                }
            },
            new StallTier
            {
                entries = new[]
                {
                    new StallEntry
                    {
                        parrotLine = "Hold on—",
                        guardReply = "Waste my time again and you're done.",
                        replySeconds = 2f,
                        patienceDelta = 1
                    }
                }
            },
            new StallTier
            {
                entries = new[]
                {
                    new StallEntry
                    {
                        parrotLine = "Wait, I—",
                        guardReply = "I said enough.",
                        replySeconds = 1.5f,
                        patienceDelta = 1
                    }
                }
            }
        };
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (openingLines != null)
        {
            for (int i = 0; i < openingLines.Length; i++)
            {
                if (openingLines[i].seconds < 0.1f)
                {
                    TimedLine line = openingLines[i];
                    line.seconds = 0.1f;
                    openingLines[i] = line;
                }
            }
        }

        if (stallTiers != null)
        {
            for (int t = 0; t < stallTiers.Length; t++)
            {
                StallEntry[] entries = stallTiers[t].entries;
                if (entries == null)
                    continue;

                for (int e = 0; e < entries.Length; e++)
                {
                    if (entries[e].replySeconds < 0.1f)
                    {
                        StallEntry entry = entries[e];
                        entry.replySeconds = 0.1f;
                        entries[e] = entry;
                    }
                }
            }
        }

        ClampTimedSeconds(breakLines);
        ClampTimedSeconds(silenceReplies);

        if (disguiseSets == null)
            return;

        var disguiseSeen = new HashSet<int>();
        var optionIds = new HashSet<string>();

        for (int i = 0; i < disguiseSets.Length; i++)
        {
            DisguiseDialogueSet set = disguiseSets[i];
            if (set.disguise != null)
            {
                int effectiveId = set.disguise.ItemId != 0 ? set.disguise.ItemId : set.disguise.DisguiseId;
                if (!disguiseSeen.Add(effectiveId))
                    Debug.LogWarning($"[{nameof(NpcDialogueInfo)}] '{name}' has duplicate disguise set for '{set.disguise.name}'.", this);
            }

            ValidateSpecialOption(set.optionA, optionIds);
            ValidateSpecialOption(set.optionB, optionIds);

            if (set.optionA.replySeconds < 0.1f)
                set.optionA.replySeconds = 0.1f;
            if (set.optionB.replySeconds < 0.1f)
                set.optionB.replySeconds = 0.1f;

            disguiseSets[i] = set;
        }
    }

    private void ValidateSpecialOption(SpecialOption option, HashSet<string> optionIds)
    {
        if (!string.IsNullOrEmpty(option.optionId) && !optionIds.Add(option.optionId))
            Debug.LogWarning($"[{nameof(NpcDialogueInfo)}] '{name}' duplicate optionId '{option.optionId}'.", this);

        if (option.mode == SpecialMode.Branching && option.tree == null)
            Debug.LogWarning($"[{nameof(NpcDialogueInfo)}] '{name}' branching option '{option.optionId}' has no tree.", this);
    }

    private static void ClampTimedSeconds(TimedLine[] lines)
    {
        if (lines == null)
            return;

        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].seconds < 0.1f)
            {
                TimedLine line = lines[i];
                line.seconds = 0.1f;
                lines[i] = line;
            }
        }
    }
#endif
}
