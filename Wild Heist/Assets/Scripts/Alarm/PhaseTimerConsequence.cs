using System;
using UnityEngine;

public enum PhaseTimerAction
{
    Start = 0,
    Reduce = 1,
    ClampTo = 2
}

[Serializable]
[AlarmConsequenceName("Phase Timer")]
public class PhaseTimerConsequence : AlarmConsequence
{
    [SerializeField] private PhaseTimerAction action = PhaseTimerAction.Start;
    [SerializeField, Min(0f)] private float seconds = 900f;

    public PhaseTimerConsequence()
    {
    }

    public PhaseTimerConsequence(PhaseTimerAction action, float seconds)
    {
        this.action = action;
        this.seconds = seconds;
    }

    public override void Apply(AlarmSystem alarmSystem)
    {
        switch (action)
        {
            case PhaseTimerAction.Start:
                alarmSystem.StartPhaseTimer(seconds);
                break;
            case PhaseTimerAction.Reduce:
                alarmSystem.ReduceRemainingTime(seconds);
                break;
            case PhaseTimerAction.ClampTo:
                alarmSystem.ClampRemainingTime(seconds);
                break;
        }
    }
}
