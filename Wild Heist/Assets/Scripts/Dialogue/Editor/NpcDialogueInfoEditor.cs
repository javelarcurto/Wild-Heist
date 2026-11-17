using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NpcDialogueInfo))]
public class NpcDialogueInfoEditor : Editor
{
    private static readonly string[] TabLabels = { "Informação Crucial", "Diálogo Comum", "Por Disfarce" };
    private static int selectedTab;

    private SerializedProperty npcName;
    private SerializedProperty crucialInfo;
    private SerializedProperty commonDialogue;
    private SerializedProperty disguiseBranches;
    private SerializedProperty undisguisedDialogue;

    private void OnEnable()
    {
        npcName = serializedObject.FindProperty("npcName");
        crucialInfo = serializedObject.FindProperty("crucialInfo");
        commonDialogue = serializedObject.FindProperty("commonDialogue");
        disguiseBranches = serializedObject.FindProperty("disguiseBranches");
        undisguisedDialogue = serializedObject.FindProperty("undisguisedDialogue");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(npcName);
        EditorGUILayout.Space();

        selectedTab = GUILayout.Toolbar(selectedTab, TabLabels);
        EditorGUILayout.Space();

        if (selectedTab == 0)
        {
            EditorGUILayout.HelpBox("Na ordem: 1ª interação = 1ª fala, 2ª = 2ª... Depois alterna com o Diálogo Comum.", MessageType.None);
            EditorGUILayout.PropertyField(crucialInfo, new GUIContent("Falas"), true);
        }
        else if (selectedTab == 1)
        {
            EditorGUILayout.HelpBox("Sorteada sem repetir a última fala, quando houver mais de uma.", MessageType.None);
            EditorGUILayout.PropertyField(commonDialogue, new GUIContent("Falas"), true);
        }
        else
        {
            EditorGUILayout.HelpBox("Falas específicas ativadas de acordo com o disfarce atualmente equipado pelo Infiltrado.", MessageType.None);
            EditorGUILayout.PropertyField(disguiseBranches, new GUIContent("Branches de Disfarce"), true);
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(undisguisedDialogue, new GUIContent("Falas Sem Disfarce"), true);
        }

        serializedObject.ApplyModifiedProperties();
    }
}
