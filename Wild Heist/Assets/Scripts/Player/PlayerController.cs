using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;

public class PlayerController : NetworkBehaviour
{
[SerializeField]
 private Transform cameraTarget;

[SerializeField]
 private int characterId = -1;

[SerializeField]
 private float groundCheckDistance = 0.15f;

[SerializeField]
 private float groundCheckRadius = 0.25f;

[SerializeField]
 private LayerMask groundLayerMask;

    private PlayerInputHandler inputHandler;
    private bool isGrounded;
    private bool isHidden = false;
    private bool isInputBlocked = false;

[SerializeField]
 private float jumpForce = 7f;

    private float lastAppliedYaw = float.NaN;
    private float lastJumpTime = -10f;
    private Transform mainCameraTransform;

[SerializeField]
 private GameObject meshPlayer;

    private IPlayerMovementOverride movementOverride;
    private PlayerNameController nameController;
    private PlayerNetworkController networkController;
    private Collider playerCollider;
    private Rigidbody playerRigidbody;
    private PlayerStamina playerStamina;
    private PlayerPushController pushController;

[SerializeField]
 private float sneakSpeed = 5f;

[SerializeField]
 private float sprintSpeed = 20f;

[SerializeField]
 private float walkSpeed = 10f;

    private const float RotationChangeThreshold = 0.01f;

    public int CharacterId
    {
        get => characterId;
        set => characterId = value;
    }

    public ulong ControllingClientId => networkController != null ? networkController.ControllingClientId : ulong.MaxValue;
    public bool IsControlled => networkController != null && networkController.IsControlled;
    public bool IsInputBlocked => isInputBlocked;
    public bool IsLocallyControlled => networkController != null && networkController.IsLocallyControlled;
    public static PlayerController LocalInstance { get; set; }
    public Vector2 MoveInput => inputHandler != null ? inputHandler.MoveInput : Vector2.zero;

    public void ForceLocalControl()
    {
        if (networkController != null)
            networkController.ForceLocalControl();
    }

    public void ForceReleaseLocalControl()
    {
        if (networkController != null)
            networkController.ForceReleaseLocalControl();
    }

    public void OnLocalPlayerCleanedUp()
    {
        if (movementOverride != null)
            movementOverride.OnLocalControlLost();

        if (inputHandler != null)
            inputHandler.DisableInput();

        if (playerStamina != null)
            playerStamina.SetSprinting(false);
    }

    public void OnLocalPlayerInitialized()
    {
        if (inputHandler != null)
            inputHandler.EnableInput();

        SetupCinemachineCamera();
    }

    public override void OnNetworkDespawn()
    {
        if (playerStamina != null)
            playerStamina.SetSprinting(false);

        base.OnNetworkDespawn();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (cameraTarget == null)
            cameraTarget = transform;
    }

    public void OnTeleported()
    {
        lastAppliedYaw = float.NaN;
    }

    public void SetControllingClientServer(ulong clientId)
    {
        if (networkController != null)
            networkController.SetControllingClientServer(clientId);
    }

    public void SetInputBlocked(bool blocked)
    {
        isInputBlocked = blocked;

        if (inputHandler != null)
            inputHandler.SetInputBlocked(blocked);

        if (blocked)
        {
            if (playerStamina != null)
                playerStamina.SetSprinting(false);

            if (movementOverride != null)
                movementOverride.OnLocalControlLost();

            if (playerRigidbody != null && !playerRigidbody.isKinematic)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);
        }
    }

    public void SetPlayerNameServer(string name)
    {
        if (nameController != null)
            nameController.SetPlayerNameServer(name);
    }

    public void SetupCinemachineCamera()
    {
        CinemachineCamera cinemachineCam = Object.FindFirstObjectByType<CinemachineCamera>();

        if (cinemachineCam != null && cameraTarget != null)
        {
            cinemachineCam.Target.TrackingTarget = cameraTarget;
            cinemachineCam.Follow = cameraTarget;
            cinemachineCam.LookAt = cameraTarget;
            cinemachineCam.PreviousStateIsValid = false;
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
            mainCameraTransform = mainCam.transform;
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (networkController != null)
            networkController.TeleportClientRpc(position, rotation);
    }

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody>();
        playerCollider = GetComponent<Collider>();
        movementOverride = GetComponent<IPlayerMovementOverride>();
        pushController = GetComponent<PlayerPushController>();
        networkController = GetComponent<PlayerNetworkController>();
        inputHandler = GetComponent<PlayerInputHandler>();
        playerStamina = GetComponent<PlayerStamina>();
        nameController = GetComponent<PlayerNameController>();

        if (nameController == null)
            nameController = GetComponentInChildren<PlayerNameController>(true);
    }

    private void CheckGrounded()
    {
        if (playerCollider == null)
        {
            isGrounded = false;
            return;
        }

        Vector3 origin = playerCollider.bounds.center;
        float castDistance = playerCollider.bounds.extents.y + groundCheckDistance;
        isGrounded = Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out _, castDistance, groundLayerMask, QueryTriggerInteraction.Ignore);
    }

    private void ClampUnintendedUpwardVelocity()
    {
        if (playerRigidbody == null || playerRigidbody.isKinematic)
            return;

        if (Time.time > lastJumpTime + 0.6f && playerRigidbody.linearVelocity.y > 2.5f)
            playerRigidbody.linearVelocity = new Vector3(playerRigidbody.linearVelocity.x, 2.0f, playerRigidbody.linearVelocity.z);
    }

    private void FixedUpdate()
    {
        if (!IsLocallyControlled)
            return;

        float cameraYaw = (mainCameraTransform != null) ? mainCameraTransform.eulerAngles.y : transform.eulerAngles.y;

        if (movementOverride != null && movementOverride.IsOverridingMovement)
        {
            if (playerStamina != null)
                playerStamina.SetSprinting(false);

            if (playerRigidbody != null)
                playerRigidbody.linearVelocity = movementOverride.GetMovementVelocity();

            if (movementOverride.IsOverridingRotation)
            {
                Quaternion targetRotation = movementOverride.GetTargetRotation();
                playerRigidbody.MoveRotation(Quaternion.Slerp(playerRigidbody.rotation, targetRotation, movementOverride.GetRotationSpeed() * Time.fixedDeltaTime));
                lastAppliedYaw = float.NaN;
            }

            return;
        }

        CheckGrounded();
        HandleJump();
        HandleMovement(cameraYaw);
        HandleRotation(cameraYaw);
        ClampUnintendedUpwardVelocity();
    }

private void HandleHideToggle()
{
    if (inputHandler != null && inputHandler.IsHide)
    {
        if (PlayerHide.CanHide && isGrounded)
        {
            SetHideState(!isHidden);
        }
        else if (isHidden)
        {
            SetHideState(false);
        }
    }
}

    private void HandleJump()
    {
        if (inputHandler == null || !inputHandler.ConsumeJump() || isInputBlocked || isHidden) return;
        if (movementOverride != null && !movementOverride.CanJump) return;
        if (!isGrounded) return;

        lastJumpTime = Time.time;

        if (playerRigidbody != null)
            playerRigidbody.linearVelocity = new Vector3(playerRigidbody.linearVelocity.x, jumpForce, playerRigidbody.linearVelocity.z);
    }

    private void HandleMovement(float cameraYaw)
    {
        if (isInputBlocked)
        {
            if (playerStamina != null)
                playerStamina.SetSprinting(false);

            if (playerRigidbody != null)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);

            return;
        }

        if (isHidden)
        {
            if (playerStamina != null)
                playerStamina.SetSprinting(false);

            if (playerRigidbody != null)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);

            return;
        }

        Vector2 currentInput = MoveInput;
        Vector3 relativeMovement;

        if (mainCameraTransform != null)
        {
            Quaternion cameraRotation = Quaternion.Euler(0f, cameraYaw, 0f);
            Vector3 cameraForward = cameraRotation * Vector3.forward;
            Vector3 cameraRight = cameraRotation * Vector3.right;

            relativeMovement = cameraRight * currentInput.x + cameraForward * currentInput.y;
        }
        else
        {
            relativeMovement = new Vector3(currentInput.x, 0f, currentInput.y);
        }

        if (relativeMovement.sqrMagnitude > 1f)
            relativeMovement.Normalize();

        bool isSneak = inputHandler != null && inputHandler.IsSneak;
        bool isSprinting = inputHandler != null && inputHandler.IsSprinting;
        bool hasMovementInput = relativeMovement.sqrMagnitude > 0.001f;
        bool canSprint = playerStamina != null && playerStamina.CanSprint;
        bool isActuallySprinting = isSprinting && canSprint && isGrounded && hasMovementInput && !isSneak;

        float currentSpeed;
        if (isSneak && isGrounded)
            currentSpeed = sneakSpeed;
        else if (isActuallySprinting)
            currentSpeed = sprintSpeed;
        else
            currentSpeed = walkSpeed;

        if (playerStamina != null)
        {
            bool isSneakGrounded = isSneak && isGrounded && !isActuallySprinting;

            playerStamina.SetSprinting(isActuallySprinting);
            playerStamina.SetSneaking(isSneakGrounded);

            if (isActuallySprinting)
                playerStamina.ConsumeSprintStamina();
        }

        Vector3 targetVelocity = relativeMovement * currentSpeed;

        if (playerRigidbody != null)
        {
            float horizontalSpeed = relativeMovement.magnitude * currentSpeed;

            if (horizontalSpeed > 0.001f)
            {
                float stepDist = horizontalSpeed * Time.fixedDeltaTime;

                if (playerRigidbody.SweepTest(relativeMovement, out RaycastHit hit, stepDist + 0.08f, QueryTriggerInteraction.Ignore))
                {
                    bool shouldBlock = false;

                    if (hit.rigidbody == null)
                        shouldBlock = true;
                    else
                    {
                        bool hasDoor = hit.rigidbody.TryGetComponent<DoorController>(out DoorController door);
                        bool hasHinge = hit.rigidbody.TryGetComponent<HingeJoint>(out HingeJoint hinge);
                        bool isDoorLocked = hasDoor && door.IsLocked;

                        if (isDoorLocked)
                            shouldBlock = true;
                        else if (hasHinge || hasDoor)
                        {
                            NetworkObject doorNetObj = hit.rigidbody.GetComponentInParent<NetworkObject>();

                            if (doorNetObj == null)
                                doorNetObj = hit.rigidbody.GetComponent<NetworkObject>();

                            if (doorNetObj != null && pushController != null)
                                pushController.TryPush(doorNetObj, relativeMovement, hit.point, true);

                            float forwardSpeedIntoDoor = Vector3.Dot(targetVelocity, -hit.normal);
                            float maxPushAdvanceSpeed = 30f;

                            if (forwardSpeedIntoDoor > maxPushAdvanceSpeed)
                            {
                                float excess = forwardSpeedIntoDoor - maxPushAdvanceSpeed;
                                targetVelocity += hit.normal * excess;
                            }
                        }
                        else if (hit.rigidbody.isKinematic)
                            shouldBlock = true;
                    }

                    if (shouldBlock)
                    {
                        float penetrationDot = Vector3.Dot(targetVelocity, -hit.normal);

                        if (penetrationDot > 0f)
                            targetVelocity += hit.normal * penetrationDot;
                    }
                }
            }

            playerRigidbody.linearVelocity = new Vector3(targetVelocity.x, playerRigidbody.linearVelocity.y, targetVelocity.z);
        }
    }

    private void HandleRotation(float cameraYaw)
    {
        if (isInputBlocked || isHidden) return;

        bool firstCall = float.IsNaN(lastAppliedYaw);
        bool yawChanged = !firstCall && Mathf.Abs(Mathf.DeltaAngle(lastAppliedYaw, cameraYaw)) > RotationChangeThreshold;

        if (!firstCall && !yawChanged) return;

        Quaternion targetRotation = Quaternion.Euler(0f, cameraYaw, 0f);

        playerRigidbody.MoveRotation(targetRotation);
        lastAppliedYaw = cameraYaw;
    }

    private void SetHideState(bool hide)
{
    isHidden = hide;
    PlayerHide.isHidden = hide;

    if (meshPlayer != null)
        meshPlayer.SetActive(!hide);
}

    private void Update()
    {
        if (!IsLocallyControlled)
            return;

        HandleHideToggle();
    }
}