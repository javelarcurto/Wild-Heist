using UnityEngine;

public static class HorizontalLineOfSight
{
    public static bool IsBlocked(
        Transform sensor,
        Transform playerRoot,
        Vector3 origin,
        Vector3 playerPosition,
        LayerMask obstacleMask,
        LayerMask seeThroughMask)
    {
        Vector3 from = origin;
        Vector3 to = playerPosition;
        from.y = origin.y;
        to.y = origin.y;

        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.01f)
            return false;

        Vector3 direction = delta / distance;
        RaycastHit[] hits = Physics.RaycastAll(from, direction, distance, obstacleMask | seeThroughMask, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0)
            return false;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (hitTransform == sensor || hitTransform.IsChildOf(sensor))
                continue;

            if (IsInLayerMask(hits[i].collider.gameObject.layer, seeThroughMask))
                continue;

            return !IsHitOnPlayer(hitTransform, playerRoot);
        }

        return false;
    }

    public static bool IsInLayerMask(int layer, LayerMask mask)
    {
        return (mask.value & (1 << layer)) != 0;
    }

    private static bool IsHitOnPlayer(Transform hitTransform, Transform playerRoot)
    {
        return hitTransform == playerRoot || hitTransform.IsChildOf(playerRoot);
    }
}
