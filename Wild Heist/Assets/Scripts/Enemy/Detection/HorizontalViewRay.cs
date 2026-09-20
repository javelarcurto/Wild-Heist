using UnityEngine;

public static class HorizontalViewRay
{
    public static float GetReach(
        Vector3 origin,
        Vector3 directionFlat,
        float maxDistance,
        LayerMask obstacleMask,
        Transform sensor,
        RaycastHit[] hitsBuffer)
    {
        directionFlat.y = 0f;
        if (hitsBuffer == null || hitsBuffer.Length == 0 || maxDistance <= 0f || directionFlat.sqrMagnitude < 0.0001f)
            return 0f;

        directionFlat.Normalize();

        int hitCount = Physics.RaycastNonAlloc(
            origin,
            directionFlat,
            hitsBuffer,
            maxDistance,
            obstacleMask,
            QueryTriggerInteraction.Ignore);

        if (hitCount <= 0)
            return maxDistance;

        float nearest = maxDistance;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            Transform hitTransform = hitsBuffer[i].transform;
            if (sensor != null && (hitTransform == sensor || hitTransform.IsChildOf(sensor)))
                continue;

            float distance = hitsBuffer[i].distance;
            if (!found || distance < nearest)
            {
                nearest = distance;
                found = true;
            }
        }

        return found ? nearest : maxDistance;
    }
}
