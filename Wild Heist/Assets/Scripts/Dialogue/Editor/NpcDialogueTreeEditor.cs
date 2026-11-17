using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NpcDialogueTree))]
public class NpcDialogueTreeEditor : Editor
{
    private SerializedProperty entryNodeId;
    private SerializedProperty nodes;

    private void OnEnable()
    {
        entryNodeId = serializedObject.FindProperty("entryNodeId");
        nodes = serializedObject.FindProperty("nodes");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(entryNodeId);
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Question nodes need exactly 4 choices. Ending nodes close the conversation after a reply window.", MessageType.Info);

        if (nodes != null)
        {
            EditorGUILayout.PropertyField(nodes.FindPropertyRelative("Array.size"), new GUIContent("Node Count"));
            for (int i = 0; i < nodes.arraySize; i++)
            {
                SerializedProperty node = nodes.GetArrayElementAtIndex(i);
                SerializedProperty kind = node.FindPropertyRelative("kind");
                bool isQuestion = kind.enumValueIndex == (int)NpcDialogueTree.TreeNodeKind.Question;

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField($"Node {i}", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(node.FindPropertyRelative("nodeId"));
                EditorGUILayout.PropertyField(kind);
                EditorGUILayout.PropertyField(node.FindPropertyRelative("guardLine"));

                if (isQuestion)
                {
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("responseSeconds"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("choices"), true);
                }
                else
                {
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("replySeconds"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("eventId"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("outcome"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("pissedAfter"));
                }

                EditorGUILayout.EndVertical();
                EditorGUILayout.Space();
            }
        }

        serializedObject.ApplyModifiedProperties();
    }
}
