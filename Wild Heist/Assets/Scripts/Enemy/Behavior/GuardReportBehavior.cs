using UnityEngine;

[AddComponentMenu("Wild Heist/NPC/Capabilities/Guard Report")]
public class GuardReportBehavior : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float reportSpeed = 4.5f;
    [SerializeField, Min(0.1f)] private float repathInterval = 0.5f;
    [SerializeField, Min(0.1f)] private float talkDistance = 1.5f;
    [SerializeField, Min(0.1f)] private float talkDuration = 3f;
    [SerializeField, Min(1f)] private float reportTimeout = 20f;
    [SerializeField, Min(0f)] private float reportCooldown = 5f;
    [SerializeField] private string talkAnimationTrigger = "";

    private float lastReportEndTime = float.NegativeInfinity;

    public float ReportSpeed => reportSpeed;
    public float RepathInterval => repathInterval;
    public float TalkDistance => talkDistance;
    public float TalkDuration => talkDuration;
    public float ReportTimeout => reportTimeout;
    public string TalkAnimationTrigger => talkAnimationTrigger;

    public bool IsOnCooldown => Time.time < lastReportEndTime + reportCooldown;

    public void MarkReportEnded()
    {
        lastReportEndTime = Time.time;
    }
}
