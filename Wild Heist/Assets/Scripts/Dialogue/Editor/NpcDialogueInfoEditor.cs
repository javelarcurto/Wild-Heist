using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NpcDialogueInfo))]
public class NpcDialogueInfoEditor : Editor
{
    private static readonly string[] TabLabels =
    {
        "Opening",
        "Stall",
        "Break",
        "Silence",
        "Disguises",
        "Crucial / Comum",
        "Branches Disfarce"
    };

    private static int selectedTab;

    private SerializedProperty npcName;
    private SerializedProperty openingLines;
    private SerializedProperty stallTiers;
    private SerializedProperty breakLines;
    private SerializedProperty silenceReplies;
    private SerializedProperty disguiseSets;
    private SerializedProperty crucialInfo;
    private SerializedProperty commonDialogue;
    private SerializedProperty disguiseBranches;
    private SerializedProperty undisguisedDialogue;

    private void OnEnable()
    {
        npcName = serializedObject.FindProperty("npcName");
        openingLines = serializedObject.FindProperty("openingLines");
        stallTiers = serializedObject.FindProperty("stallTiers");
        breakLines = serializedObject.FindProperty("breakLines");
        silenceReplies = serializedObject.FindProperty("silenceReplies");
        disguiseSets = serializedObject.FindProperty("disguiseSets");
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

        switch (selectedTab)
        {
            case 0:
                EditorGUILayout.HelpBox("Guard opening lines when Talk starts. seconds = response wait time before silence.", MessageType.None);
                EditorGUILayout.PropertyField(openingLines, new GUIContent("Opening Lines"), true);
                break;
            case 1:
                EditorGUILayout.HelpBox("One stall pool per patience (0–3). Patience 2 replies should threaten the player.", MessageType.None);
                DrawStallTiers();
                break;
            case 2:
                EditorGUILayout.HelpBox("Spoken when patience would rise above 3, just before the guard reacts.", MessageType.None);
                EditorGUILayout.PropertyField(breakLines, new GUIContent("Break Lines"), true);
                break;
            case 3:
                EditorGUILayout.HelpBox("Guard replies when the player chooses Say nothing or the timer runs out.", MessageType.None);
                EditorGUILayout.PropertyField(silenceReplies, new GUIContent("Silence Replies"), true);
                break;
            case 4:
                EditorGUILayout.HelpBox("Each disguise unlocks option A and B (buttons 2 and 3). Simple fires eventId; Branching opens a tree.", MessageType.None);
                DrawDisguiseSets();
                break;
            case 5:
                EditorGUILayout.HelpBox("Diálogo Sequencial Padrão: Falas-chave em ordem, seguidas por falas comuns sorteadas.", MessageType.None);
                EditorGUILayout.PropertyField(crucialInfo, new GUIContent("Informação Crucial"), true);
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(commonDialogue, new GUIContent("Diálogo Comum"), true);
                break;
            case 6:
                EditorGUILayout.HelpBox("Falas específicas ativadas de acordo com o disfarce atualmente equipado pelo Infiltrado.", MessageType.None);
                EditorGUILayout.PropertyField(disguiseBranches, new GUIContent("Branches de Disfarce"), true);
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(undisguisedDialogue, new GUIContent("Falas Sem Disfarce"), true);
                break;
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawStallTiers()
    {
        if (stallTiers == null)
            return;

        EditorGUILayout.PropertyField(stallTiers.FindPropertyRelative("Array.size"), new GUIContent("Tier Count"));
        for (int i = 0; i < stallTiers.arraySize; i++)
        {
            SerializedProperty tier = stallTiers.GetArrayElementAtIndex(i);
            EditorGUILayout.PropertyField(tier, new GUIContent($"Patience {i}"), true);
        }
    }

    private void DrawDisguiseSets()
    {
        if (disguiseSets == null)
            return;

        EditorGUILayout.PropertyField(disguiseSets.FindPropertyRelative("Array.size"), new GUIContent("Set Count"));
        for (int i = 0; i < disguiseSets.arraySize; i++)
        {
            SerializedProperty set = disguiseSets.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Disguise Set {i}", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(set.FindPropertyRelative("disguise"));
            DrawSpecialOption(set.FindPropertyRelative("optionA"), "Option A (button 2)");
            DrawSpecialOption(set.FindPropertyRelative("optionB"), "Option B (button 3)");
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space();
        }
    }

    private static void DrawSpecialOption(SerializedProperty option, string title)
    {
        if (option == null)
            return;

        EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
        EditorGUILayout.PropertyField(option.FindPropertyRelative("optionId"));
        SerializedProperty mode = option.FindPropertyRelative("mode");
        EditorGUILayout.PropertyField(mode);
        EditorGUILayout.PropertyField(option.FindPropertyRelative("parrotLine"));

        bool branching = mode.enumValueIndex == (int)NpcDialogueInfo.SpecialMode.Branching;
        if (branching)
        {
            EditorGUILayout.PropertyField(option.FindPropertyRelative("tree"));
        }
        else
        {
            EditorGUILayout.PropertyField(option.FindPropertyRelative("guardReply"));
            EditorGUILayout.PropertyField(option.FindPropertyRelative("replySeconds"));
            EditorGUILayout.PropertyField(option.FindPropertyRelative("patienceDelta"));
            EditorGUILayout.PropertyField(option.FindPropertyRelative("eventId"));
            EditorGUILayout.PropertyField(option.FindPropertyRelative("lockAfterUse"));
        }
    }
}
