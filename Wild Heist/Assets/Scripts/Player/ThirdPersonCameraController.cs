using Unity.Cinemachine;
using UnityEngine;

/// <summary>Ajusta framing over-the-shoulder, colisão em espaços apertados e feedback de movimento da câmera.</summary>
[DefaultExecutionOrder(-10)]
public class ThirdPersonCameraController : MonoBehaviour
{
    public static ThirdPersonCameraController Instance { get; private set; }

    [Header("Cinemachine References")]
    [SerializeField] private CinemachineCamera virtualCamera;
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
    [SerializeField] private CinemachinePanTilt panTilt;

    [Header("Base Over-The-Shoulder Framing")]
    [SerializeField] private Vector3 baseShoulderOffset = new Vector3(0.55f, 0.22f, 0f);
    [SerializeField] private float baseVerticalArmLength = 0.2f;
    [SerializeField] private float baseDistance = 2.8f;
    [SerializeField] private float baseFov = 60f;

    [Header("Tight Space & Elevator Handling")]
    [SerializeField] private LayerMask environmentMask = (1 << 0) | (1 << 3) | (1 << 7) | (1 << 14) | (1 << 15);
    [SerializeField] private float tightSpaceCheckRadius = 0.22f;
    [SerializeField] private float sideWallCheckDistance = 1.35f;
    [SerializeField] private float ceilingCheckDistance = 1.6f;
    [SerializeField] private float tightSpaceDistance = 1.45f;
    [SerializeField] private float tightSpaceShoulderX = 0.26f;
    [SerializeField] private float tightSpaceFovBoost = 5f;
    [SerializeField] private float shoulderWallPushMinX = 0.18f;

    [Header("Pitch-Adaptive Framing")]
    [SerializeField] private float lookDownDistancePull = 0.35f;
    [SerializeField] private float lookDownHeightLift = 0.22f;
    [SerializeField] private float lookUpDistancePull = 0.65f;
    [SerializeField] private float lookUpArmReduction = 0.15f;

    [Header("Movement Juice")]
    [SerializeField] private float sprintFovBoost = 7f;
    [SerializeField] private float sprintDistanceBoost = 0.35f;
    [SerializeField] private float sneakFovOffset = -4f;
    [SerializeField] private float sneakDistanceOffset = -0.35f;
    [SerializeField] private float sneakHeightOffset = -0.22f;

    [Header("Head Bob & Stride Sway")]
    [SerializeField] private float walkBobFrequency = 7.5f;
    [SerializeField] private float walkBobAmplitudeY = 0.014f;
    [SerializeField] private float walkBobAmplitudeX = 0.009f;
    [SerializeField] private float sprintBobFrequency = 11.5f;
    [SerializeField] private float sprintBobAmplitudeY = 0.028f;
    [SerializeField] private float sprintBobAmplitudeX = 0.018f;

    [Header("Landing Impact")]
    [SerializeField] private float landingDipStrength = 0.22f;
    [SerializeField] private float landingMaxAirTime = 1.2f;
    [SerializeField] private float landingRecoverySpeed = 12f;
    [SerializeField] private float landingDutchKick = 0.85f;

    [Header("Smoothing")]
    [SerializeField] private float framingSmoothSpeed = 10f;
    [SerializeField] private float tightSpaceSmoothSpeed = 14f;
    [SerializeField] private float fovSmoothSpeed = 8f;
    [SerializeField] private float shoulderSwapSpeed = 10f;

    private PlayerController boundPlayer;
    private float targetCameraSide = 1f;
    private float currentCameraSide = 1f;
    private float currentDistance;
    private Vector3 currentShoulderOffset;
    private float currentVerticalArmLength;
    private float currentFov;
    private float currentEnclosure;
    private float bobPhase;
    private float landingDip;
    private float landingDutch;
    private Vector3 currentBobOffset;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        Instance = this;

        if (virtualCamera == null)
            virtualCamera = GetComponent<CinemachineCamera>();

        if (thirdPersonFollow == null)
            thirdPersonFollow = GetComponent<CinemachineThirdPersonFollow>();

        if (panTilt == null)
            panTilt = GetComponent<CinemachinePanTilt>();

        currentDistance = baseDistance;
        currentShoulderOffset = baseShoulderOffset;
        currentVerticalArmLength = baseVerticalArmLength;
        currentFov = baseFov;

        if (thirdPersonFollow != null)
            currentCameraSide = thirdPersonFollow.CameraSide;

        targetCameraSide = currentCameraSide;
    }

    private void OnEnable()
    {
        if (boundPlayer == null && PlayerController.LocalInstance != null)
            BindPlayer(PlayerController.LocalInstance);
    }

    private void OnDestroy()
    {
        UnbindPlayer();

        if (Instance == this)
            Instance = null;
    }

    public void BindPlayer(PlayerController player)
    {
        if (boundPlayer == player)
            return;

        UnbindPlayer();
        boundPlayer = player;

        if (boundPlayer != null)
            boundPlayer.OnLanded += HandlePlayerLanded;
    }

    public void UnbindPlayer()
    {
        if (boundPlayer != null)
        {
            boundPlayer.OnLanded -= HandlePlayerLanded;
            boundPlayer = null;
        }
    }

    public void SwapShoulder()
    {
        targetCameraSide = targetCameraSide > 0.5f ? 0f : 1f;
    }

    public void SetShoulderSide(float side)
    {
        targetCameraSide = Mathf.Clamp01(side);
    }

    private void HandlePlayerLanded(float airborneTime)
    {
        if (airborneTime < 0.12f)
            return;

        float intensity = Mathf.Clamp01(airborneTime / landingMaxAirTime);
        landingDip = Mathf.Max(landingDip, landingDipStrength * intensity);
        landingDutch = landingDutchKick * intensity * (targetCameraSide >= 0.5f ? 1f : -1f);
    }

    private void LateUpdate()
    {
        if (virtualCamera == null || thirdPersonFollow == null)
            return;

        if (boundPlayer == null && PlayerController.LocalInstance != null)
            BindPlayer(PlayerController.LocalInstance);

        Transform target = virtualCamera.Target.TrackingTarget;
        if (target == null)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        ProbeEnvironment(target, out float enclosureTarget, out float shoulderSideClearance, out float ceilingClearance);
        currentEnclosure = Mathf.Lerp(currentEnclosure, enclosureTarget, ExpLerp(tightSpaceSmoothSpeed, dt));

        float tilt = panTilt != null ? panTilt.TiltAxis.Value : 0f;
        float downT = Mathf.Clamp01(tilt / 65f);
        float upT = Mathf.Clamp01(-tilt / 45f);

        PlayerMoveMode moveMode = boundPlayer != null ? boundPlayer.CurrentMoveMode : PlayerMoveMode.Idle;
        bool isGrounded = boundPlayer == null || boundPlayer.IsGrounded;
        bool isMoving = boundPlayer != null && boundPlayer.MoveInput.sqrMagnitude > 0.01f;

        float modeDistanceOffset = 0f;
        float modeHeightOffset = 0f;
        float modeFovOffset = 0f;

        switch (moveMode)
        {
            case PlayerMoveMode.Run:
                modeDistanceOffset = sprintDistanceBoost;
                modeFovOffset = sprintFovBoost;
                break;
            case PlayerMoveMode.Sneak:
                modeDistanceOffset = sneakDistanceOffset;
                modeHeightOffset = sneakHeightOffset;
                modeFovOffset = sneakFovOffset;
                break;
        }

        Vector3 targetBob = Vector3.zero;
        if (isGrounded && isMoving && (moveMode == PlayerMoveMode.Walk || moveMode == PlayerMoveMode.Run))
        {
            float freq = moveMode == PlayerMoveMode.Run ? sprintBobFrequency : walkBobFrequency;
            float ampY = moveMode == PlayerMoveMode.Run ? sprintBobAmplitudeY : walkBobAmplitudeY;
            float ampX = moveMode == PlayerMoveMode.Run ? sprintBobAmplitudeX : walkBobAmplitudeX;

            bobPhase += dt * freq;
            targetBob.y = Mathf.Sin(bobPhase * 2f) * ampY;
            targetBob.x = Mathf.Cos(bobPhase) * ampX;
        }
        else
        {
            bobPhase = 0f;
        }

        currentBobOffset = Vector3.Lerp(currentBobOffset, targetBob, ExpLerp(12f, dt));

        landingDip = Mathf.Lerp(landingDip, 0f, ExpLerp(landingRecoverySpeed, dt));
        landingDutch = Mathf.Lerp(landingDutch, 0f, ExpLerp(landingRecoverySpeed * 0.8f, dt));

        float openDistance = baseDistance + modeDistanceOffset - (downT * lookDownDistancePull) - (upT * lookUpDistancePull);
        float targetDistance = Mathf.Lerp(openDistance, Mathf.Min(openDistance, tightSpaceDistance), currentEnclosure);

        float wallFactor = Mathf.Clamp01(shoulderSideClearance);
        float desiredShoulderX = Mathf.Lerp(baseShoulderOffset.x, tightSpaceShoulderX, currentEnclosure);
        desiredShoulderX = Mathf.Lerp(shoulderWallPushMinX, desiredShoulderX, wallFactor);

        float desiredShoulderY = baseShoulderOffset.y + modeHeightOffset + (downT * lookDownHeightLift) - landingDip;
        Vector3 targetShoulderOffset = new Vector3(
            desiredShoulderX + currentBobOffset.x,
            desiredShoulderY + currentBobOffset.y,
            baseShoulderOffset.z);

        float targetArmLength = (baseVerticalArmLength - (upT * lookUpArmReduction)) * Mathf.Lerp(0.35f, 1f, ceilingClearance);
        float targetFov = baseFov + modeFovOffset + (currentEnclosure * tightSpaceFovBoost);

        float frameAlpha = ExpLerp(framingSmoothSpeed, dt);
        currentDistance = Mathf.Lerp(currentDistance, targetDistance, frameAlpha);
        currentShoulderOffset = Vector3.Lerp(currentShoulderOffset, targetShoulderOffset, frameAlpha);
        currentVerticalArmLength = Mathf.Lerp(currentVerticalArmLength, targetArmLength, frameAlpha);
        currentFov = Mathf.Lerp(currentFov, targetFov, ExpLerp(fovSmoothSpeed, dt));
        currentCameraSide = Mathf.Lerp(currentCameraSide, targetCameraSide, ExpLerp(shoulderSwapSpeed, dt));

        thirdPersonFollow.CameraDistance = currentDistance;
        thirdPersonFollow.ShoulderOffset = currentShoulderOffset;
        thirdPersonFollow.VerticalArmLength = Mathf.Max(0f, currentVerticalArmLength);
        thirdPersonFollow.CameraSide = currentCameraSide;

        var lens = virtualCamera.Lens;
        lens.FieldOfView = currentFov;
        lens.Dutch = landingDutch;
        virtualCamera.Lens = lens;
    }

    private void ProbeEnvironment(
        Transform target,
        out float enclosure,
        out float activeShoulderClearance,
        out float ceilingClearance)
    {
        Vector3 origin = target.position;
        float yaw = panTilt != null ? panTilt.PanAxis.Value : transform.eulerAngles.y;
        Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);

        Vector3 forward = yawRot * Vector3.forward;
        Vector3 right = yawRot * Vector3.right;

        float backClearance = CastClearance(origin, -forward, baseDistance + 0.4f);
        float leftClearance = CastClearance(origin, -right, sideWallCheckDistance);
        float rightClearance = CastClearance(origin, right, sideWallCheckDistance);
        ceilingClearance = CastClearance(origin, Vector3.up, ceilingCheckDistance);

        activeShoulderClearance = currentCameraSide >= 0.5f ? rightClearance : leftClearance;

        float horizontalSqueeze = 1f - Mathf.Clamp01((leftClearance + rightClearance) * 0.5f);
        float backSqueeze = 1f - backClearance;
        float ceilingSqueeze = 1f - ceilingClearance;

        enclosure = Mathf.Clamp01(Mathf.Max(horizontalSqueeze * 0.85f + backSqueeze * 0.35f, ceilingSqueeze * 0.7f + backSqueeze * 0.4f));
    }

    private float CastClearance(Vector3 origin, Vector3 direction, float maxDistance)
    {
        if (maxDistance <= 0.01f)
            return 1f;

        if (Physics.SphereCast(origin, tightSpaceCheckRadius, direction, out RaycastHit hit, maxDistance, environmentMask, QueryTriggerInteraction.Ignore))
            return Mathf.Clamp01(hit.distance / maxDistance);

        return 1f;
    }

    private static float ExpLerp(float speed, float dt)
    {
        return 1f - Mathf.Exp(-speed * dt);
    }
}
