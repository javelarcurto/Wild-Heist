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
    [SerializeField] private string npcName = "Guard";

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

    public string NpcName => npcName;
    public int CrucialCount => crucialInfo != null ? crucialInfo.Length : 0;
    public int CommonCount => commonDialogue != null ? commonDialogue.Length : 0;
    public int UndisguisedCount => undisguisedDialogue != null ? undisguisedDialogue.Length : 0;
    public bool HasAnyLine => CrucialCount > 0 || CommonCount > 0;

    public string GetCrucial(int index) => crucialInfo[index];
    public string GetCommon(int index) => commonDialogue[index];
    public string GetUndisguised(int index) => undisguisedDialogue[index];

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
}
