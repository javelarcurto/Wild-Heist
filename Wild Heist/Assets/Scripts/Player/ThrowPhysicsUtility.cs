using UnityEngine;

public static class ThrowPhysicsUtility
{
    public const float MinThrowSpeed = 4.5f;
    public const float MaxThrowSpeed = 16.5f;
    public const float UpwardArcLift = 0.22f;
    public const float MinAimVerticalComponent = -0.25f;
    public const float WeightExponent = 0.55f;
    public const float MinWeightMultiplier = 0.35f;
    public const float MaxWeightMultiplier = 1.25f;

    public static Vector3 CalculateSafeThrowReleasePosition(Transform playerTransform, Collider playerCollider, Transform holdPoint, Collider itemCollider = null)
    {
        Vector3 chestOrigin = playerTransform.position + Vector3.up * 1.15f;
        Vector3 desiredPos = holdPoint != null ? holdPoint.position : chestOrigin + playerTransform.forward * 0.9f;

        Vector3 toDesired = desiredPos - chestOrigin;
        float distance = toDesired.magnitude;
        if (distance <= 0.01f)
            return chestOrigin;

        Vector3 direction = toDesired / distance;
        RaycastHit[] hits = Physics.SphereCastAll(chestOrigin, 0.18f, direction, distance, ~0, QueryTriggerInteraction.Ignore);

        float closestValidDistance = distance;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hitCol = hits[i].collider;
            if (hitCol == null)
                continue;

            if (hitCol == playerCollider || hitCol.transform.IsChildOf(playerTransform))
                continue;

            if (itemCollider != null && (hitCol == itemCollider || hitCol.transform.IsChildOf(itemCollider.transform)))
                continue;

            if (hits[i].distance < closestValidDistance)
                closestValidDistance = hits[i].distance;
        }

        if (closestValidDistance < distance)
            return chestOrigin + direction * Mathf.Max(0.2f, closestValidDistance - 0.1f);

        return desiredPos;
    }

    public static Vector3 CalculateThrowVelocity(Vector3 rawAimDirection, Vector3 fallbackForward, float chargeNormalized, float itemWeight)
    {
        Vector3 safeAim = IsFiniteVector(rawAimDirection) && rawAimDirection.sqrMagnitude > 0.0001f ? rawAimDirection.normalized : fallbackForward.normalized;

        if (safeAim.sqrMagnitude <= 0.0001f)
            safeAim = Vector3.forward;

        if (safeAim.y < MinAimVerticalComponent)
        {
            safeAim.y = MinAimVerticalComponent;
            safeAim.Normalize();
        }

        Vector3 launchDirection = (safeAim + Vector3.up * UpwardArcLift).normalized;
        float clampedCharge = Mathf.Clamp01(chargeNormalized);
        float baseSpeed = Mathf.Lerp(MinThrowSpeed, MaxThrowSpeed, clampedCharge);
        float weightMultiplier = GetWeightMultiplier(itemWeight);

        return launchDirection * (baseSpeed * weightMultiplier);
    }

    public static Vector3 CalculateThrowAngularVelocity(Transform playerTransform, float chargeNormalized, float itemWeight)
    {
        float clampedCharge = Mathf.Clamp01(chargeNormalized);
        float spinRate = Mathf.Lerp(1.5f, 4.5f, clampedCharge) / Mathf.Max(0.5f, itemWeight);
        return playerTransform.right * spinRate;
    }

    public static float GetWeightMultiplier(float itemWeight)
    {
        float effectiveWeight = Mathf.Max(0.25f, itemWeight);
        float multiplier = 1f / Mathf.Pow(effectiveWeight, WeightExponent);
        return Mathf.Clamp(multiplier, MinWeightMultiplier, MaxWeightMultiplier);
    }

    private static bool IsFiniteVector(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}