using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

[CustomEditor(typeof(Enemy))]
public class EnemyEditor : Editor
{
    private SerializedProperty archetypeProperty;
    private bool showMovement = true;
    private bool showVision = true;
    private bool showSightConfirm = true;
    private bool showHearing = true;
    private bool showChase = true;
    private bool showInvestigate = true;
    private bool showAlarm = true;
    private bool showReport = true;
    private bool showPatrol = true;
    private bool showRest = true;
    private bool showAnimation = true;
    private bool showAlarmLevels;

    private void OnEnable()
    {
        archetypeProperty = serializedObject.FindProperty("archetype");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        Enemy enemy = (Enemy)target;
        NpcArchetype archetype = (NpcArchetype)archetypeProperty.enumValueIndex;

        EditorGUILayout.PropertyField(archetypeProperty);
        EditorGUILayout.HelpBox(NpcArchetypeRules.Describe(archetype), MessageType.Info);

        List<string> errors = new();
        List<string> warnings = new();
        NpcArchetypeRules.TryValidate(enemy, errors, warnings);
        for (int i = 0; i < errors.Count; i++)
            EditorGUILayout.HelpBox(errors[i], MessageType.Error);
        for (int i = 0; i < warnings.Count; i++)
            EditorGUILayout.HelpBox(warnings[i], MessageType.Warning);

        if (Application.isPlaying)
        {
            EditorGUILayout.LabelField("Runtime", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("State", enemy.CurrentState.ToString());
            EditorGUILayout.LabelField("Resting", enemy.Rest != null && enemy.Rest.IsResting ? "Yes" : "No");
        }

        DrawDefaultInspectorExceptArchetype();

        EditorGUILayout.Space();
        if (GUILayout.Button("Collapse sibling modules"))
            CollapseSiblings(enemy);

        NpcSightResponse sight = NpcArchetypeRules.SightResponse(archetype);
        NpcNoiseResponse noise = NpcArchetypeRules.NoiseResponse(archetype);

        if (archetype != NpcArchetype.Camera)
        {
            showMovement = EditorGUILayout.Foldout(showMovement, "Movement", true);
            if (showMovement)
                DrawMovementSection(enemy, sight);
        }

        showVision = EditorGUILayout.Foldout(showVision, "Vision", true);
        if (showVision)
        {
            DrawComponentFields(enemy.GetComponent<PlayerDetection>(), "detectionShape", "detectionRadius", "viewAngleDegrees", "obstacleMask", "seeThroughMask", "maxFloorSeparation", "floorMask");
            DrawComponentFields(enemy.GetComponent<PlayerDetection>(), "minimumDialogueRadius", "dialogueReachMargin", "radiusRestoreSeconds");
        }

        if (sight != NpcSightResponse.None)
        {
            showSightConfirm = EditorGUILayout.Foldout(showSightConfirm, "Sight Confirm", true);
            if (showSightConfirm)
                DrawComponentFields(enemy.GetComponent<SightConfirmBehavior>(), "confirmDuration", "turnSpeed", "spottingStartedClip", "playerConfirmedClip");
        }

        if (noise != NpcNoiseResponse.None)
        {
            showHearing = EditorGUILayout.Foldout(showHearing, "Hearing", true);
            if (showHearing)
                DrawComponentFields(enemy.GetComponent<NoiseHearing>(), "hearingRange", "alertThreshold", "riseRate", "decayRate");
        }

        if (sight == NpcSightResponse.Chase)
        {
            showChase = EditorGUILayout.Foldout(showChase, "Chase", true);
            if (showChase)
                DrawComponentFields(enemy.GetComponent<ChaseBehavior>(), "chaseSpeed", "chaseRadius", "loseSightGraceSeconds", "postLeashRadius", "catchDistance");
        }

        if (noise != NpcNoiseResponse.None || NpcArchetypeRules.IsDispatchReceiver(archetype))
        {
            showInvestigate = EditorGUILayout.Foldout(showInvestigate, "Investigate", true);
            if (showInvestigate)
                DrawComponentFields(enemy.GetComponent<InvestigateBehavior>(), "investigateSpeed", "searchDuration", "searchSweepAngle");
        }

        if (sight == NpcSightResponse.RaiseAlarm)
        {
            showAlarm = EditorGUILayout.Foldout(showAlarm, "Alarm", true);
            if (showAlarm && archetype != NpcArchetype.Camera)
                DrawComponentFields(enemy.GetComponent<AlarmBehavior>(), "approachSpeed", "arriveDistance");
        }

        if (sight == NpcSightResponse.ReportToGuard || NpcArchetypeRules.AllowsOptionalGuardReport(archetype))
        {
            showReport = EditorGUILayout.Foldout(showReport, "Report", true);
            if (showReport)
                DrawComponentFields(enemy.GetComponent<GuardReportBehavior>(), "reportSpeed", "repathInterval", "talkDistance", "talkDuration", "reportTimeout", "reportCooldown", "talkAnimationTrigger");
        }

        showPatrol = EditorGUILayout.Foldout(showPatrol, "Patrol", true);
        if (showPatrol)
        {
            DrawComponentFields(enemy.GetComponent<PatrolBehavior>(), "patrolPath", "patrolMode", "waitTimeAtWaypoint", "lookAngularSpeed", "lookArriveAngle");
            DrawComponentFields(enemy.GetComponent<NpcRoutine>(), "actions");
        }

        if (NpcArchetypeRules.CanRest(archetype))
        {
            showRest = EditorGUILayout.Foldout(showRest, "Rest", true);
            if (showRest)
                DrawComponentFields(enemy.GetComponent<EnemyRestController>(), "startsResting", "restPatrolPath", "awakePatrolPath", "dialogueWhileResting", "dialogueWhileAwake", "wakeAnimationTrigger");
        }

        showAnimation = EditorGUILayout.Foldout(showAnimation, "Animation", true);
        if (showAnimation)
            DrawComponentFields(enemy.GetComponent<EnemyAnimationDriver>(), "animator", "speedParameter", "runParameter", "attackParameter");

        showAlarmLevels = EditorGUILayout.Foldout(showAlarmLevels, "Alarm level (placeholder)", true);
        if (showAlarmLevels)
            DrawComponentFields(enemy.GetComponent<EnemyAlarmResponse>(), "levels");

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawDefaultInspectorExceptArchetype()
    {
        SerializedProperty iterator = serializedObject.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.name == "m_Script" || iterator.name == "archetype")
                continue;
            EditorGUILayout.PropertyField(iterator, true);
        }
    }

    private static void DrawMovementSection(Enemy enemy, NpcSightResponse sight)
    {
        DrawComponentFields(enemy.GetComponent<NavMeshMovement>(), "speed");

        switch (sight)
        {
            case NpcSightResponse.Chase:
                DrawComponentFields(enemy.GetComponent<ChaseBehavior>(), "chaseSpeed");
                break;
            case NpcSightResponse.RaiseAlarm:
                DrawComponentFields(enemy.GetComponent<AlarmBehavior>(), "approachSpeed");
                break;
            case NpcSightResponse.ReportToGuard:
                DrawComponentFields(enemy.GetComponent<GuardReportBehavior>(), "reportSpeed");
                break;
        }
    }

    private static void DrawComponentFields(Object component, params string[] propertyNames)
    {
        if (component == null)
        {
            EditorGUILayout.HelpBox("Component missing.", MessageType.Warning);
            return;
        }

        SerializedObject so = new SerializedObject(component);
        so.Update();
        for (int i = 0; i < propertyNames.Length; i++)
        {
            SerializedProperty property = so.FindProperty(propertyNames[i]);
            if (property != null)
                EditorGUILayout.PropertyField(property, true);
        }

        so.ApplyModifiedProperties();
    }

    private static void CollapseSiblings(Enemy enemy)
    {
        MonoBehaviour[] behaviours = enemy.GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] == null || behaviours[i] == enemy)
                continue;

            InternalEditorUtility.SetIsInspectorExpanded(behaviours[i], false);
        }

        InternalEditorUtility.RepaintAllViews();
    }
}
