using TMPro;
using Unity.Cinemachine;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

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

    [Header("Push Settings")]
    [SerializeField] private float pushForceMultiplier = 8f;
    [SerializeField] private float pushInterval = 0.15f;
    [SerializeField] private float maxObjectPushVelocity = 6f;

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
    private bool isSprinting;
    private bool isSneak;
    private bool isGrounded;
    private bool jumpRequested;
    private PlayerInputActions inputActions;
    private Vector2 moveInput;
    private Vector2 lookInput;
    private Transform mainCameraTransform;
    private float lastAppliedYaw = float.NaN;
    private const float RotationChangeThreshold = 0.01f;
    private float lastPushTime;
    private NetworkObject sustainedPushTarget;
    private Vector3 sustainedPushDirection;
    private Vector3 sustainedPushPoint;
    private float sustainedPushExpireTime;
    private float lastJumpTime = -10f;
    private bool isInputBlocked = false;

    public static PlayerController LocalInstance { get; private set; }
    public bool IsInputBlocked => isInputBlocked;
    public Vector2 MoveInput => moveInput;
    private readonly NetworkVariable<ulong> controllingClientId = new NetworkVariable<ulong>(ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public ulong ControllingClientId => controllingClientId.Value;
    public bool IsControlled => controllingClientId.Value != ulong.MaxValue;
    public bool IsLocallyControlled => controllingClientId.Value != ulong.MaxValue && NetworkManager.Singleton != null && controllingClientId.Value == NetworkManager.Singleton.LocalClientId;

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
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerRigidbody.constraints = RigidbodyConstraints.FreezeRotation;
        playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;

        if (cameraTarget == null)
            cameraTarget = transform;

        if (playerNameCanvas == null)
            playerNameCanvas = GetComponentInChildren<Canvas>(true);

        if (playerNameText == null && playerNameCanvas != null)
            playerNameText = playerNameCanvas.GetComponentInChildren<TextMeshProUGUI>(true);

        networkPlayerName.OnValueChanged += HandlePlayerNameChanged;
        controllingClientId.OnValueChanged += HandleControllingClientChanged;

        if (!networkPlayerName.Value.IsEmpty)
            SetPlayerNameUI(networkPlayerName.Value.ToString());
        else if (IsControlled)
            SetPlayerNameUI($"Player {controllingClientId.Value + 1}");
        else
            SetPlayerNameUI(string.Empty);

        if (IsLocallyControlled)
            InitializeAsLocalPlayer();
        else
            CleanupLocalPlayer();
    }

    public override void OnGainedOwnership()
    {
        base.OnGainedOwnership();
        if (IsLocallyControlled)
            InitializeAsLocalPlayer();
        else
            CleanupLocalPlayer();
    }

    public override void OnLostOwnership()
    {
        base.OnLostOwnership();
        CleanupLocalPlayer();
    }

    private void HandleControllingClientChanged(ulong prev, ulong current)
    {
        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;

        if (current == localClientId && current != ulong.MaxValue)
            InitializeAsLocalPlayer();
        else
            CleanupLocalPlayer();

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
        if (IsServer)
            controllingClientId.Value = clientId;
    }

    private void InitializeAsLocalPlayer()
    {
        LocalInstance = this;

        if (playerRigidbody != null)
            playerRigidbody.isKinematic = false;

        if (playerNameCanvas != null)
            playerNameCanvas.gameObject.SetActive(false);

        if (inputActions == null)
        {
            inputActions = new PlayerInputActions();

            inputActions.Player.Move.performed += OnMovePerformed;
            inputActions.Player.Move.canceled += OnMoveCanceled;

            inputActions.Player.Look.performed += OnLookPerformed;
            inputActions.Player.Look.canceled += OnLookCanceled;

            inputActions.Player.Sprint.performed += OnSprintPerformed;
            inputActions.Player.Sprint.canceled += OnSprintCanceled;

            inputActions.Player.Sneak.performed += OnSneakPerformed;
            inputActions.Player.Sneak.canceled += OnSneakCanceled;

            inputActions.Player.Jump.performed += OnJumpPerformed;

            inputActions.Enable();
        }

        if (TryGetComponent<PlayerInteraction>(out var interaction))
            interaction.EnableInput();

        if (TryGetComponent<PlayerClimb>(out var climbing))
            climbing.EnableInput();

        SetupCinemachineCamera();
    }

    private void CleanupLocalPlayer()
    {
        if (LocalInstance == this)
            LocalInstance = null;

        if (movementOverride != null)
            movementOverride.OnLocalControlLost();

        if (playerRigidbody != null)
        {
            if (!playerRigidbody.isKinematic)
            {
                playerRigidbody.linearVelocity = Vector3.zero;
                playerRigidbody.angularVelocity = Vector3.zero;
                playerRigidbody.useGravity = true;
            }

            playerRigidbody.isKinematic = true;
        }

        moveInput = Vector2.zero;
        lookInput = Vector2.zero;
        isSprinting = false;
        isSneak = false;
        jumpRequested = false;

        if (inputActions != null)
        {
            inputActions.Player.Move.performed -= OnMovePerformed;
            inputActions.Player.Move.canceled -= OnMoveCanceled;
            inputActions.Player.Look.performed -= OnLookPerformed;
            inputActions.Player.Look.canceled -= OnLookCanceled;
            inputActions.Player.Sprint.performed -= OnSprintPerformed;
            inputActions.Player.Sprint.canceled -= OnSprintCanceled;
            inputActions.Player.Sneak.performed -=OnSneakPerformed;
            inputActions.Player.Sneak.canceled -= OnSneakCanceled;
            inputActions.Player.Jump.performed -= OnJumpPerformed;

            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }

        if (TryGetComponent<PlayerInteraction>(out var interaction))
            interaction.DisableInput();

        if (TryGetComponent<PlayerClimb>(out var climbing))
            climbing.DisableInput();

        if (playerNameCanvas != null)
        {
            if (IsControlled && !IsLocallyControlled)
                playerNameCanvas.gameObject.SetActive(true);
            else
                playerNameCanvas.gameObject.SetActive(false);
        }
    }

    public void SetInputBlocked(bool blocked)
    {
        isInputBlocked = blocked;
        if (blocked)
        {
            moveInput = Vector2.zero;
            lookInput = Vector2.zero;
            isSprinting = false;
            isSneak = false;
            jumpRequested = false;

            if (movementOverride != null)
                movementOverride.OnLocalControlLost();

            if (playerRigidbody != null && !playerRigidbody.isKinematic)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);
        }
    }

    #endregion
    #region Input Handlers

    private void OnMovePerformed(InputAction.CallbackContext context) => moveInput = context.ReadValue<Vector2>();
    private void OnMoveCanceled(InputAction.CallbackContext context) => moveInput = Vector2.zero;
    private void OnLookPerformed(InputAction.CallbackContext context) => lookInput = context.ReadValue<Vector2>();
    private void OnLookCanceled(InputAction.CallbackContext context) => lookInput = Vector2.zero;
    private void OnSprintPerformed(InputAction.CallbackContext context) => isSprinting = true;
    private void OnSprintCanceled(InputAction.CallbackContext context) => isSprinting = false;
    private void OnSneakPerformed(InputAction.CallbackContext context) => isSneak = true;
    private void OnSneakCanceled(InputAction.CallbackContext context) => isSneak = false;

    private void OnJumpPerformed(InputAction.CallbackContext context)
    {
        if (!IsOwner || isInputBlocked || (movementOverride != null && !movementOverride.CanJump)) return;
        if (isGrounded) jumpRequested = true;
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
        if (IsServer && sustainedPushTarget != null)
        {
            if (Time.time < sustainedPushExpireTime)
                ApplyContinuousPush(sustainedPushTarget, sustainedPushDirection, sustainedPushPoint);
            else
                ResetSustainedPush();
        }

        if (!IsLocallyControlled)
            return;

        float cameraYaw = (mainCameraTransform != null) ? mainCameraTransform.eulerAngles.y : transform.eulerAngles.y;
        if (movementOverride != null && movementOverride.IsOverridingMovement)
        {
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
        if (isInputBlocked)
            return;

        bool firstCall = float.IsNaN(lastAppliedYaw);
        bool yawChanged = !firstCall && Mathf.Abs(Mathf.DeltaAngle(lastAppliedYaw, cameraYaw)) > RotationChangeThreshold;

        if (!firstCall && !yawChanged)
            return;

        Quaternion targetRotation = Quaternion.Euler(0f, cameraYaw, 0f);
        playerRigidbody.MoveRotation(targetRotation);
        lastAppliedYaw = cameraYaw;
    }

    private void HandleMovement(float cameraYaw)
    {
        if (isInputBlocked)
        {
            if (playerRigidbody != null)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);
            return;
        }

        Vector3 relativeMovement;

        if (mainCameraTransform != null)
        {
            Quaternion cameraRotation = Quaternion.Euler(0f, cameraYaw, 0f);
            Vector3 cameraForward = cameraRotation * Vector3.forward;
            Vector3 cameraRight = cameraRotation * Vector3.right;

            relativeMovement = cameraRight * moveInput.x + cameraForward * moveInput.y;
        }
        else
            relativeMovement = new Vector3(moveInput.x, 0f, moveInput.y);

        if (relativeMovement.sqrMagnitude > 1f)
            relativeMovement.Normalize();

     float currentSpeed;

        if(isSneak && isGrounded)
            currentSpeed = sneakSpeed;

        else if(isSprinting && isGrounded)
            currentSpeed = sprintSpeed;

        else
            currentSpeed = walkSpeed;
   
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
                        bool hasDoor = hit.rigidbody.TryGetComponent<Door>(out var door);
                        bool hasHinge = hit.rigidbody.TryGetComponent<HingeJoint>(out _);
                        bool isDoorLocked = hasDoor && door.IsLocked;

                        if (isDoorLocked)
                            shouldBlock = true;

                        else if (hasHinge || hasDoor)
                        {

                            NetworkObject doorNetObj = hit.rigidbody.GetComponentInParent<NetworkObject>() ?? hit.rigidbody.GetComponent<NetworkObject>();
                            if (doorNetObj != null)
                                RequestPush(doorNetObj, relativeMovement, hit.point, true);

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

    private void HandleJump()
    {
        if (!jumpRequested || isInputBlocked) return;
        jumpRequested = false;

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
    #region Physical Pushing & Collision

    private void OnCollisionStay(Collision collision)
    {
        if (!IsLocallyControlled || moveInput == Vector2.zero) return;

        NetworkObject targetNetObj = collision.gameObject.GetComponentInParent<NetworkObject>() ?? collision.gameObject.GetComponent<NetworkObject>();
        if (targetNetObj == null || targetNetObj == NetworkObject) return;

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            if (carryable.IsCarried) return;
            if (!carryable.CanBePushed) return;
        }

        Vector3 pushDirection = transform.forward;
        Vector3 contactPoint = collision.contacts.Length > 0 ? collision.contacts[0].point : targetNetObj.transform.position;
        if (collision.contacts.Length > 0)
        {
            Vector3 contactNormal = -collision.contacts[0].normal;
            contactNormal.y = 0f;
            if (contactNormal.sqrMagnitude > 0.01f)
                pushDirection = contactNormal.normalized;
        }

        bool hasDoor = targetNetObj.TryGetComponent<Door>(out var door);
        bool hasHinge = targetNetObj.TryGetComponent<HingeJoint>(out _);
        if (hasDoor && door.IsLocked) return;

        RequestPush(targetNetObj, pushDirection, contactPoint, hasDoor || hasHinge);
    }

    private void RequestPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint, bool isDoorOrHinge)
    {
        if (targetNetObj == null || targetNetObj == NetworkObject) return;
        if (Time.time < lastPushTime + pushInterval) return;

        lastPushTime = Time.time;

        if (IsServer)
        {
            if (isDoorOrHinge)
            {
                sustainedPushTarget = targetNetObj;
                sustainedPushDirection = pushDirection;
                sustainedPushPoint = contactPoint;
                sustainedPushExpireTime = Time.time + pushInterval * 3f;
            }
            else
                ApplyPush(targetNetObj, pushDirection, contactPoint);
        }
        else
        {
            if (isDoorOrHinge)
                UpdateSustainedPushServerRpc(targetNetObj.NetworkObjectId, pushDirection, contactPoint);
            else
                PushObjectServerRpc(targetNetObj.NetworkObjectId, pushDirection, contactPoint);
        }
    }

    private Collider ignoredDoorCollider;
    private float lastDiagLogTime;

    [ServerRpc]
    private void UpdateSustainedPushServerRpc(ulong targetObjectId, Vector3 pushDirection, Vector3 contactPoint, ServerRpcParams rpcParams = default)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetNetObj)) return;

        float distance = Vector3.Distance(transform.position, targetNetObj.transform.position);
        if (distance > 6f)
        {
            ResetSustainedPush();
            return;
        }

        if (playerCollider != null && targetNetObj.TryGetComponent<Collider>(out var doorCol))
        {
            if (ignoredDoorCollider != doorCol)
            {
                if (ignoredDoorCollider != null)
                    Physics.IgnoreCollision(playerCollider, ignoredDoorCollider, false);

                ignoredDoorCollider = doorCol;
                Physics.IgnoreCollision(playerCollider, ignoredDoorCollider, true);
            }
        }

        sustainedPushTarget = targetNetObj;
        sustainedPushDirection = pushDirection;
        sustainedPushPoint = contactPoint;
        sustainedPushExpireTime = Time.time + pushInterval * 3f;
    }

    private void ResetSustainedPush()
    {
        if (ignoredDoorCollider != null && playerCollider != null)
        {
            Physics.IgnoreCollision(playerCollider, ignoredDoorCollider, false);
            ignoredDoorCollider = null;
        }

        sustainedPushTarget = null;
    }

    [ServerRpc]
    private void PushObjectServerRpc(ulong targetObjectId, Vector3 pushDirection, Vector3 contactPoint, ServerRpcParams rpcParams = default)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetNetObj)) return;

        float distance = Vector3.Distance(transform.position, targetNetObj.transform.position);
        if (distance > 6f) return;

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable))
        {
            if (carryable.IsCarried || !carryable.CanBePushed) return;
        }

        ApplyPush(targetNetObj, pushDirection, contactPoint);
    }

    private void ApplyContinuousPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint)
    {
        if (targetNetObj == null)
        {
            ResetSustainedPush();
            return;
        }

        if (!targetNetObj.TryGetComponent<Rigidbody>(out var targetRb) || targetRb.isKinematic)
        {
            ResetSustainedPush();
            return;
        }

        float effectiveMass = Mathf.Clamp(targetRb.mass, 1f, 50f);
        Vector3 force = pushDirection * (pushForceMultiplier * effectiveMass * 30f);

        if (targetRb.TryGetComponent<HingeJoint>(out var hinge))
        {
            Vector3 anchorWorld = hinge.connectedBody != null ? hinge.connectedBody.transform.TransformPoint(hinge.anchor) : targetRb.transform.TransformPoint(hinge.anchor);
            Vector3 lever = (contactPoint != Vector3.zero ? contactPoint : targetRb.worldCenterOfMass) - anchorWorld;
            Vector3 torque = Vector3.Cross(lever, force);
            Vector3 hingeAxisWorld = targetRb.transform.TransformDirection(hinge.axis);

            float torqueMagnitude = Vector3.Dot(torque, hingeAxisWorld);
            float minTorque = 160f;
            if (Mathf.Abs(torqueMagnitude) < minTorque)
                torqueMagnitude = Mathf.Sign(torqueMagnitude != 0 ? torqueMagnitude : 1f) * minTorque;

            targetRb.AddTorque(hingeAxisWorld * torqueMagnitude, ForceMode.Force);

            if (contactPoint != Vector3.zero)
                targetRb.AddForceAtPosition(force * 0.5f, contactPoint, ForceMode.Force);

            if (Time.time > lastDiagLogTime + 0.2f)
            {
                lastDiagLogTime = Time.time;

                string contactNames = "Nenhum";
                if (targetNetObj.TryGetComponent<Collider>(out var doorCol))
                {
                    Collider[] overlapped = Physics.OverlapBox(doorCol.bounds.center, doorCol.bounds.extents * 1.05f, targetRb.rotation, ~0, QueryTriggerInteraction.Ignore);
                    if (overlapped != null && overlapped.Length > 0)
                    {
                        contactNames = "";
                        for (int i = 0; i < overlapped.Length && i < 4; i++)
                        {
                            if (overlapped[i] != doorCol)
                                contactNames += overlapped[i].gameObject.name + ", ";
                        }
                    }
                }
            }
        }
        else
        {
            if (contactPoint != Vector3.zero)
                targetRb.AddForceAtPosition(force, contactPoint, ForceMode.Force);
            else
                targetRb.AddForce(force, ForceMode.Force);
        }

        if (targetRb.angularVelocity.sqrMagnitude > 64f)
            targetRb.angularVelocity = targetRb.angularVelocity.normalized * 8f;
    }

    private void ApplyPush(NetworkObject targetNetObj, Vector3 pushDirection, Vector3 contactPoint)
    {
        if (targetNetObj == null) return;
        if (!targetNetObj.TryGetComponent<Rigidbody>(out var targetRb) || targetRb.isKinematic) return;

        float effectiveMass = Mathf.Clamp(targetRb.mass, 1f, 50f);
        Vector3 force = pushDirection * (pushForceMultiplier * effectiveMass * 2.5f);

        if (contactPoint != Vector3.zero)
            targetRb.AddForceAtPosition(force, contactPoint, ForceMode.Impulse);
        else
            targetRb.AddForce(force, ForceMode.Impulse);

        if (targetRb.TryGetComponent<HingeJoint>(out var hinge))
        {
            Vector3 anchorWorld = hinge.connectedBody != null ? hinge.connectedBody.transform.TransformPoint(hinge.anchor) : targetRb.transform.TransformPoint(hinge.anchor);
            Vector3 lever = (contactPoint != Vector3.zero ? contactPoint : targetRb.worldCenterOfMass) - anchorWorld;
            Vector3 torque = Vector3.Cross(lever, force);
            targetRb.AddTorque(torque * 3f, ForceMode.Impulse);
        }

        Vector3 horizontalVel = new Vector3(targetRb.linearVelocity.x, 0f, targetRb.linearVelocity.z);
        if (horizontalVel.sqrMagnitude > maxObjectPushVelocity * maxObjectPushVelocity)
        {
            horizontalVel = horizontalVel.normalized * maxObjectPushVelocity;
            targetRb.linearVelocity = new Vector3(horizontalVel.x, targetRb.linearVelocity.y, horizontalVel.z);
        }

        if (targetRb.linearVelocity.y > 1.5f)
            targetRb.linearVelocity = new Vector3(targetRb.linearVelocity.x, 1.5f, targetRb.linearVelocity.z);

        if (targetRb.angularVelocity.sqrMagnitude > 36f)
            targetRb.angularVelocity = targetRb.angularVelocity.normalized * 6f;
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

    public void ForceLocalControl() => InitializeAsLocalPlayer();
    public void ForceReleaseLocalControl() => CleanupLocalPlayer();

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

    [ClientRpc]
    public void TeleportClientRpc(Vector3 position, Quaternion rotation)
    {
        if (playerRigidbody != null && !playerRigidbody.isKinematic)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }

        lastAppliedYaw = float.NaN;

        if (TryGetComponent<NetworkTransform>(out var netTransform))
        {
            if (netTransform.CanCommitToTransform)
                netTransform.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);
        }
        else
            transform.SetPositionAndRotation(position, rotation);
    }

    #endregion
    #region Cleanup

    public override void OnNetworkDespawn()
    {
        controllingClientId.OnValueChanged -= HandleControllingClientChanged;
        networkPlayerName.OnValueChanged -= HandlePlayerNameChanged;

        CleanupLocalPlayer();
        base.OnNetworkDespawn();
    }

    #endregion
}