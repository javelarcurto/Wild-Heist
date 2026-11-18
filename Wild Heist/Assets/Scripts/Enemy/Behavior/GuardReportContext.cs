using UnityEngine;

public readonly struct GuardReportContext
{
    public readonly Enemy Guard;
    public readonly Vector3 DetectionPoint;
    public readonly ulong ClientId;

    public GuardReportContext(Enemy guard, Vector3 detectionPoint, ulong clientId)
    {
        Guard = guard;
        DetectionPoint = detectionPoint;
        ClientId = clientId;
    }
}

public readonly struct ReceiveReportContext
{
    public readonly Enemy Reporter;
    public readonly Vector3 DetectionPoint;
    public readonly ulong ClientId;
    public readonly float TalkDuration;

    public ReceiveReportContext(Enemy reporter, Vector3 detectionPoint, ulong clientId, float talkDuration)
    {
        Reporter = reporter;
        DetectionPoint = detectionPoint;
        ClientId = clientId;
        TalkDuration = talkDuration;
    }
}
