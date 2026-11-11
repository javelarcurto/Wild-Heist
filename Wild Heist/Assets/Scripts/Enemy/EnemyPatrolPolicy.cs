using UnityEngine;

/// <summary>Per-prefab patrol rules: sight/noise reactions and guard-dispatch registration.</summary>
public class EnemyPatrolPolicy : MonoBehaviour
{
    [SerializeField] private bool useAutomaticDefaults = true;
    [SerializeField] private bool reactOnSight = true;
    [SerializeField] private bool investigateNoise = true;
    [SerializeField] private EnemySightReaction sightReaction = EnemySightReaction.ChaseOrAlarm;
    [SerializeField] private bool registerAsDispatchableGuard;

    private bool restOverlayActive;
    private bool appliedAutomaticDefaults;

    public bool ReactOnSight => restOverlayActive ? false : reactOnSight;
    public bool InvestigateNoise => restOverlayActive ? false : investigateNoise;
    public EnemySightReaction SightReaction => sightReaction;
    public bool RegisterAsDispatchableGuard => registerAsDispatchableGuard;

    public void SetRestOverlay(bool active)
    {
        restOverlayActive = active;
    }

    public void ApplyAutomaticDefaults(ChaseBehavior chase, AlarmBehavior alarm, InvestigateBehavior investigate, NoiseHearing hearing)
    {
        if (!useAutomaticDefaults || appliedAutomaticDefaults)
            return;

        appliedAutomaticDefaults = true;

        bool canChaseOrAlarm = chase != null || alarm != null;
        reactOnSight = canChaseOrAlarm;
        investigateNoise = investigate != null && hearing != null;
        sightReaction = canChaseOrAlarm ? EnemySightReaction.ChaseOrAlarm : EnemySightReaction.None;
        registerAsDispatchableGuard = investigate != null && chase != null;
    }
}
