using UnityEngine;

[CreateAssetMenu(fileName = "NpcDialogueInfo", menuName = "Wild Heist/NPC Dialogue Info")]
public class NpcDialogueInfo : ScriptableObject
{
    [SerializeField] private string npcName = "Guard";

    [Tooltip("Informação Crucial: falas-chave, em ordem.")]
    [TextArea(2, 5)]
    [SerializeField] private string[] crucialInfo = new string[0];

    [Tooltip("Diálogo Comum: pool sorteada.")]
    [TextArea(2, 5)]
    [SerializeField] private string[] commonDialogue = { "E não me estressa!" };

    public string NpcName => npcName;
    public int CrucialCount => crucialInfo != null ? crucialInfo.Length : 0;
    public int CommonCount => commonDialogue != null ? commonDialogue.Length : 0;
    public bool HasAnyLine => CrucialCount > 0 || CommonCount > 0;

    public string GetCrucial(int index) => crucialInfo[index];
    public string GetCommon(int index) => commonDialogue[index];
}
