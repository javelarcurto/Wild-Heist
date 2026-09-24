using TMPro;
using Unity.Cinemachine;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class PlayerController : NetworkBehaviour
{
    #region References & Settings

    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 25f;
    [SerializeField] private float sprintSpeed = 35f;
    [SerializeField] private float sneakSpeed = 10f;

    [Header("Jump Settings")]
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private float groundCheckDistance = 0.15f;
    [SerializeField] private float groundCheckRadius = 0.25f;

    [Header("Ground Layer")]
    [SerializeField] private LayerMask groundLayerMask;

    [Header("Player Name Settings")]
    [SerializeField] private float nameVisibilityRange = 8f;

    [Header("Target References")]
    [SerializeField] private Transform cameraTarget;

    [Header("UI References")]
    [SerializeField] private Canvas playerNameCanvas;
    [SerializeField] private TextMeshProUGUI playerNameText;

    private Rigidbody playerRigidbody;
    private Collider playerCollider;
    private IPlayerMovementOverride movementOverride;
    private bool isGrounded;
    private Transform mainCameraTransform;
    private float lastAppliedYaw = float.NaN;
    private const float RotationChangeThreshold = 0.01f;
    private float lastJumpTime = -10f;
    private bool isInputBlocked = false;
    private PlayerPushController pushController;
    private PlayerNetworkController networkController;
    private PlayerInputHandler inputHandler;
    private PlayerStamina playerStamina;

    public static PlayerController LocalInstance { get; set; }
    public bool IsInputBlocked => isInputBlocked;
    public Vector2 MoveInput => inputHandler != null ? inputHandler.MoveInput : Vector2.zero;

    public ulong ControllingClientId => networkController != null ? networkController.ControllingClientId : ulong.MaxValue;
    public bool IsControlled => networkController != null && networkController.IsControlled;
    public bool IsLocallyControlled => networkController != null && networkController.IsLocallyControlled;

    [Header("Character Identity")]
    [SerializeField] private int characterId = -1;

    public int CharacterId
    {
        get => characterId;
        set => characterId = value;
    }

    private readonly NetworkVariable<FixedString64Bytes> networkPlayerName = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    #endregion
    #region Network Initialization & Ownership

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody>();
        playerCollider = GetComponent<Collider>();
        movementOverride = GetComponent<IPlayerMovementOverride>();
        pushController = GetComponent<PlayerPushController>();
        networkController = GetComponent<PlayerNetworkController>();
        inputHandler = GetComponent<PlayerInputHandler>();
        playerStamina = GetComponent<PlayerStamina>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (cameraTarget == null)
            cameraTarget = transform;

        if (playerNameCanvas == null)
            playerNameCanvas = GetComponentInChildren<Canvas>(true);

        if (playerNameText == null && playerNameCanvas != null)
            playerNameText = playerNameCanvas.GetComponentInChildren<TextMeshProUGUI>(true);

        networkPlayerName.OnValueChanged += HandlePlayerNameChanged;

        if (!networkPlayerName.Value.IsEmpty)
            SetPlayerNameUI(networkPlayerName.Value.ToString());
        else if (IsControlled)
            SetPlayerNameUI($"Player {ControllingClientId + 1}");
        else
            SetPlayerNameUI(string.Empty);
    }

    public void OnControllingClientChanged(ulong current, ulong localClientId)
    {
        if (playerNameCanvas != null)
        {
            if (current == localClientId && current != ulong.MaxValue)
                playerNameCanvas.gameObject.SetActive(false);
            else if (current != ulong.MaxValue)
                playerNameCanvas.gameObject.SetActive(true);
            else
                playerNameCanvas.gameObject.SetActive(false);
        }
    }

    public void SetControllingClientServer(ulong clientId)
    {
        if (networkController != null)
            networkController.SetControllingClientServer(clientId);
    }

    public void OnLocalPlayerInitialized()
    {
        if (playerNameCanvas != null)
            playerNameCanvas.gameObject.SetActive(false);

        if (inputHandler != null)
            inputHandler.EnableInput();

        SetupCinemachineCamera();
    }

    public void OnLocalPlayerCleanedUp()
    {
        if (movementOverride != null)
            movementOverride.OnLocalControlLost();

        if (inputHandler != null)
            inputHandler.DisableInput();

        if (playerStamina != null)
            playerStamina.SetSprinting(false);

        if (playerNameCanvas != null)
        {
            if (IsControlled && !IsLocallyControlled)
                playerNameCanvas.gameObject.SetActive(true);
            else
                playerNameCanvas.gameObject.SetActive(false);
        }
    }

    public void OnTeleported()
    {
        lastAppliedYaw = float.NaN;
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

    #endregion
    #region Movement & Update

    private void Update()
    {
        UpdateBillboard();
        UpdateNameVisibility();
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

    private void HandleRotation(float cameraYaw)
    {
        if (isInputBlocked) return;

        bool firstCall = float.IsNaN(lastAppliedYaw);
        bool yawChanged = !firstCall && Mathf.Abs(Mathf.DeltaAngle(lastAppliedYaw, cameraYaw)) > RotationChangeThreshold;

        if (!firstCall && !yawChanged) return;

        Quaternion targetRotation = Quaternion.Euler(0f, cameraYaw, 0f);

        playerRigidbody.MoveRotation(targetRotation);
        lastAppliedYaw = cameraYaw;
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
            relativeMovement = new Vector3(currentInput.x, 0f, currentInput.y);

        if (relativeMovement.sqrMagnitude > 1f)
            relativeMovement.Normalize();

        float currentSpeed;

        bool isSneak = inputHandler != null && inputHandler.IsSneak;
        bool isSprinting = inputHandler != null && inputHandler.IsSprinting;
        bool hasMovementInput = relativeMovement.sqrMagnitude > 0.001f;
        bool canSprint = playerStamina != null && playerStamina.CanSprint;
        bool isActuallySprinting = isSprinting && canSprint && isGrounded && hasMovementInput && !isSneak;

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
                        float penetrationDot =
                            Vector3.Dot(targetVelocity, -hit.normal);

                        if (penetrationDot > 0f)
                            targetVelocity += hit.normal * penetrationDot;
                    }
                }
            }

            playerRigidbody.linearVelocity = new Vector3(targetVelocity.x, playerRigidbody.linearVelocity.y, targetVelocity.z);
        }
    }

    private void HandleJump()
    {
        if (inputHandler == null || !inputHandler.ConsumeJump() || isInputBlocked) return;
        if (movementOverride != null && !movementOverride.CanJump) return;
        if (!isGrounded) return;

        lastJumpTime = Time.time;

        if (playerRigidbody != null)
            playerRigidbody.linearVelocity = new Vector3(playerRigidbody.linearVelocity.x, jumpForce, playerRigidbody.linearVelocity.z);
    }

    private void ClampUnintendedUpwardVelocity()
    {
        if (playerRigidbody == null || playerRigidbody.isKinematic)
            return;

        if (Time.time > lastJumpTime + 0.6f && playerRigidbody.linearVelocity.y > 2.5f)
            playerRigidbody.linearVelocity = new Vector3(playerRigidbody.linearVelocity.x, 2.0f, playerRigidbody.linearVelocity.z);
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

    #endregion
    #region Cinemachine Camera & Local Force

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

    #endregion
    #region Player Name

    public void SetPlayerNameServer(string name)
    {
        if (IsServer)
        {
            networkPlayerName.Value = new FixedString64Bytes(name);
            SetPlayerNameUI(name);
        }
    }

    private void HandlePlayerNameChanged(FixedString64Bytes prev, FixedString64Bytes current)
    {
        SetPlayerNameUI(current.ToString());
    }

    private void SetPlayerNameUI(string name)
    {
        if (playerNameText != null)
            playerNameText.text = name;
    }

    private void UpdateBillboard()
    {
        if (playerNameCanvas == null) return;

        Camera mainCam = Camera.main;
        if (mainCam != null)
            playerNameCanvas.transform.rotation = mainCam.transform.rotation;
    }

    private void UpdateNameVisibility()
    {
        if (IsLocallyControlled || !IsControlled || playerNameCanvas == null)
        {
            if (playerNameCanvas != null && (IsLocallyControlled || !IsControlled))
                playerNameCanvas.gameObject.SetActive(false);

            return;
        }

        Vector3 localPos = Vector3.zero;
        bool hasLocalPlayer = false;

        if (LocalInstance != null)
        {
            localPos = LocalInstance.transform.position;
            hasLocalPlayer = true;
        }
        else
        {
            NetworkObject localPlayerObject = NetworkManager.Singleton?.SpawnManager?.GetLocalPlayerObject();

            if (localPlayerObject != null)
            {
                localPos = localPlayerObject.transform.position;
                hasLocalPlayer = true;
            }
        }

        if (!hasLocalPlayer)
        {
            playerNameCanvas.gameObject.SetActive(false); return;
        }

        float distance = Vector3.Distance(localPos, transform.position);
        playerNameCanvas.gameObject.SetActive(distance <= nameVisibilityRange);
    }

    #endregion
    #region Teleport

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (networkController != null)
            networkController.TeleportClientRpc(position, rotation);
    }

    #endregion
    #region Cleanup

    public override void OnNetworkDespawn()
    {
        if (playerStamina != null)
            playerStamina.SetSprinting(false);

        networkPlayerName.OnValueChanged -= HandlePlayerNameChanged;
        base.OnNetworkDespawn();
    }

    #endregion
}