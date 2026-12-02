using System.Collections.Generic;
using UnityEngine;

/// <summary>Static rules table for each <see cref="NpcArchetype"/>.</summary>
public static class NpcArchetypeRules
{
    public static NpcSightResponse SightResponse(NpcArchetype archetype)
    {
        switch (archetype)
        {
            case NpcArchetype.Passive:
                return NpcSightResponse.ReportToGuard;
            case NpcArchetype.Alarmist:
            case NpcArchetype.Camera:
                return NpcSightResponse.RaiseAlarm;
            case NpcArchetype.Patroller:
            case NpcArchetype.Sentinel:
                return NpcSightResponse.Chase;
            default:
                return NpcSightResponse.None;
        }
    }

    public static NpcNoiseResponse NoiseResponse(NpcArchetype archetype)
    {
        switch (archetype)
        {
            case NpcArchetype.Patroller:
            case NpcArchetype.Alarmist:
            case NpcArchetype.Sentinel:
                return NpcNoiseResponse.InvestigateWalk;
            case NpcArchetype.Camera:
            case NpcArchetype.Passive:
            default:
                return NpcNoiseResponse.None;
        }
    }

    public static bool ListensToNoise(NpcArchetype archetype) =>
        NoiseResponse(archetype) != NpcNoiseResponse.None;

    public static bool IsDispatchReceiver(NpcArchetype archetype) =>
        archetype == NpcArchetype.Patroller || archetype == NpcArchetype.Alarmist;

    /// <summary>Alarmist uses GuardReport only as the fallback when the final alarm is already maxed.</summary>
    public static bool AllowsOptionalGuardReport(NpcArchetype archetype) =>
        archetype == NpcArchetype.Alarmist;

    public static bool CanRest(NpcArchetype archetype) =>
        archetype == NpcArchetype.Patroller || archetype == NpcArchetype.Alarmist;

    public static bool UsesAgent(NpcArchetype archetype) =>
        archetype != NpcArchetype.Camera;

    public static PatrolMode ExpectedPatrolMode(NpcArchetype archetype)
    {
        switch (archetype)
        {
            case NpcArchetype.Sentinel:
            case NpcArchetype.Camera:
                return PatrolMode.Rotation;
            default:
                return PatrolMode.Position;
        }
    }

    public static bool AssignsToCage(NpcArchetype archetype) =>
        archetype == NpcArchetype.Patroller;

    public static EnemyKind DerivedKind(NpcArchetype archetype) =>
        archetype == NpcArchetype.Camera ? EnemyKind.Camera : EnemyKind.Character;

    public static string Describe(NpcArchetype archetype)
    {
        switch (archetype)
        {
            case NpcArchetype.Patroller:
                return "Patroller: patrols, chases on sight, investigates noise.";
            case NpcArchetype.Sentinel:
                return "Sentinel: rotates in place, chases with post leash, investigates by walking.";
            case NpcArchetype.Alarmist:
                return "Alarmist: runs to nearest alarm after a confirmed sighting; when the final alarm is maxed, reports to nearest guard. Investigates noise.";
            case NpcArchetype.Passive:
                return "Passive: reports suspicious players to nearest guard.";
            case NpcArchetype.Camera:
                return "Camera: raises alarm after a confirmed sighting; when the final alarm is maxed, calls the nearest guard. Hackable; ignores noise.";
            default:
                return archetype.ToString();
        }
    }

    public static bool TryValidate(Enemy enemy, List<string> errors, List<string> warnings)
    {
        errors?.Clear();
        warnings?.Clear();
        if (enemy == null)
            return false;

        NpcArchetype archetype = enemy.Archetype;
        bool ok = true;

        if (enemy.Patrol != null && enemy.Patrol.Mode != ExpectedPatrolMode(archetype))
        {
            errors?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' archetype {archetype} expects Patrol Mode {ExpectedPatrolMode(archetype)}.");
            ok = false;
        }

        NpcNoiseResponse noise = NoiseResponse(archetype);
        bool needsHearing = noise != NpcNoiseResponse.None;
        bool needsInvestigate = noise != NpcNoiseResponse.None || IsDispatchReceiver(archetype);
        bool needsChase = SightResponse(archetype) == NpcSightResponse.Chase;
        bool needsAlarm = SightResponse(archetype) == NpcSightResponse.RaiseAlarm;
        bool needsReport = SightResponse(archetype) == NpcSightResponse.ReportToGuard;

        ok &= Require(enemy, needsChase, enemy.Chase != null, nameof(ChaseBehavior), errors);
        ok &= Require(enemy, needsAlarm, enemy.Alarm != null, nameof(AlarmBehavior), errors);
        ok &= Require(enemy, needsReport, enemy.GuardReport != null, nameof(GuardReportBehavior), errors);
        ok &= Require(enemy, needsHearing, enemy.Hearing != null, nameof(NoiseHearing), errors);
        ok &= Require(enemy, needsInvestigate, enemy.Investigate != null, nameof(InvestigateBehavior), errors);
        ok &= Require(enemy, SightResponse(archetype) != NpcSightResponse.None, enemy.SightConfirm != null, nameof(SightConfirmBehavior), errors);

        if (!needsChase && enemy.Chase != null)
            ForbidOrWarn(enemy, archetype, nameof(ChaseBehavior), errors, warnings, isHardForbid: archetype == NpcArchetype.Camera || archetype == NpcArchetype.Passive || archetype == NpcArchetype.Alarmist, ref ok);
        if (!needsAlarm && enemy.Alarm != null)
            ForbidOrWarn(enemy, archetype, nameof(AlarmBehavior), errors, warnings, isHardForbid: true, ref ok);
        if (!needsReport && enemy.GuardReport != null && !AllowsOptionalGuardReport(archetype))
            ForbidOrWarn(enemy, archetype, nameof(GuardReportBehavior), errors, warnings, isHardForbid: true, ref ok);

        if (archetype == NpcArchetype.Alarmist && enemy.GuardReport == null)
            warnings?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' is Alarmist without {nameof(GuardReportBehavior)}. When the final alarm is maxed it cannot report to guards and will only spot.");

        if (!needsHearing && enemy.Hearing != null)
            warnings?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' has {nameof(NoiseHearing)} but {archetype} ignores noise.");
        if (!needsInvestigate && enemy.Investigate != null && !IsDispatchReceiver(archetype))
            warnings?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' has {nameof(InvestigateBehavior)} but {archetype} does not investigate noise.");

        if (archetype == NpcArchetype.Camera && enemy.Dialogue != null)
        {
            errors?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' Camera must not have {nameof(NpcDialogue)}.");
            ok = false;
        }

        if (!CanRest(archetype) && enemy.Rest != null && enemy.Rest.RestEnabled)
        {
            errors?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' archetype {archetype} cannot rest. Remove or disable {nameof(EnemyRestController)}.");
            ok = false;
        }

        if (enemy.Movement != null)
        {
            float patrolSpeed = enemy.Movement.Speed;
            float reactionSpeed = GetReactionSpeed(enemy);
            if (reactionSpeed > 0f && reactionSpeed < patrolSpeed)
                warnings?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' reaction speed ({reactionSpeed:0.##}) is lower than patrol speed ({patrolSpeed:0.##}).");
        }

        return ok;
    }

    public static float GetReactionSpeed(Enemy enemy)
    {
        if (enemy == null)
            return 0f;

        switch (SightResponse(enemy.Archetype))
        {
            case NpcSightResponse.Chase:
                return enemy.Chase != null ? enemy.Chase.ChaseSpeed : 0f;
            case NpcSightResponse.RaiseAlarm:
                return enemy.Alarm != null ? enemy.Alarm.ApproachSpeed : 0f;
            case NpcSightResponse.ReportToGuard:
                return enemy.GuardReport != null ? enemy.GuardReport.ReportSpeed : 0f;
            default:
                return 0f;
        }
    }

    private static bool Require(Enemy enemy, bool needed, bool present, string componentName, List<string> errors)
    {
        if (!needed || present)
            return true;

        errors?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' archetype {enemy.Archetype} requires {componentName}.");
        return false;
    }

    private static void ForbidOrWarn(
        Enemy enemy,
        NpcArchetype archetype,
        string componentName,
        List<string> errors,
        List<string> warnings,
        bool isHardForbid,
        ref bool ok)
    {
        if (isHardForbid)
        {
            errors?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' archetype {archetype} must not have {componentName}.");
            ok = false;
        }
        else
        {
            warnings?.Add($"[{nameof(NpcArchetypeRules)}] '{enemy.name}' has unused {componentName} for archetype {archetype}.");
        }
    }
}
