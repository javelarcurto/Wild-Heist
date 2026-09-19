using UnityEngine;

public interface IPlayerMovementOverride
{
    bool IsOverridingMovement { get; }
    Vector3 GetMovementVelocity();
    bool IsOverridingRotation { get; }
    Quaternion GetTargetRotation();
    float GetRotationSpeed();
    bool CanJump { get; }
    void OnLocalControlLost();
}
