using UnityEngine;

public static class HorizontalViewRay
{
    /// <summary>Nearest opaque hit along a short segment; sensor colliders and <paramref name="seeThroughMask"/> layers are skipped.</summary>
    public static bool TryFindOpaqueHit(
        Vector3 from,
        Vector3 direction,
        float length,
        LayerMask obstacleMask,
        LayerMask seeThroughMask,
        Transform sensor,
        RaycastHit[] hitsBuffer,
        out float hitDistance)
    {
        hitDistance = length;

        if (hitsBuffer == null || hitsBuffer.Length == 0 || length <= 0f || direction.sqrMagnitude < 0.0001f)
            return false;

        LayerMask mask = obstacleMask | seeThroughMask;
        int hitCount = Physics.RaycastNonAlloc(from, direction, hitsBuffer, length, mask, QueryTriggerInteraction.Ignore);

        if (hitCount >= hitsBuffer.Length)
        {
            RaycastHit[] allHits = Physics.RaycastAll(from, direction, length, mask, QueryTriggerInteraction.Ignore);
            return TryPickNearestOpaque(allHits, allHits.Length, seeThroughMask, sensor, ref hitDistance);
        }

        return TryPickNearestOpaque(hitsBuffer, hitCount, seeThroughMask, sensor, ref hitDistance);
    }

    private static bool TryPickNearestOpaque(
        RaycastHit[] hits,
        int hitCount,
        LayerMask seeThroughMask,
        Transform sensor,
        ref float nearest)
    {
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (sensor != null && (hitTransform == sensor || hitTransform.IsChildOf(sensor)))
                continue;

            if (HorizontalLineOfSight.IsInLayerMask(hits[i].collider.gameObject.layer, seeThroughMask))
                continue;

            if (!found || hits[i].distance < nearest)
            {
                nearest = hits[i].distance;
                found = true;
            }
        }

        return found;
    }
}
