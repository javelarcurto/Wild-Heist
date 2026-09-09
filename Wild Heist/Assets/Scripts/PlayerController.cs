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

    [Header("Jump Settings")]
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private float groundCheckDistance = 0.15f;
    [SerializeField] private float groundCheckRadius = 0.25f;

    [Header("Push Settings")]
    [SerializeField] private float pushForceMultiplier = 5f;
    [SerializeField] private float pushInterval = 0.2f;

    [Header("Ground Layer")]
    [SerializeField] private LayerMask groundLayerMask = ~0;

    [Header("Player Name Settings")]
    [SerializeField] private float nameVisibilityRange = 8f;

    [Header("Target References")]
    [SerializeField] private Transform cameraTarget;

    [Header("UI References")]
    [SerializeField] private Canvas playerNameCanvas;
    [SerializeField] private TextMeshProUGUI playerNameText;

    private Rigidbody playerRigidbody;
    private Collider playerCollider;
    private bool isSprinting;
    private bool isGrounded;
    private bool jumpRequested;
    private PlayerInputActions inputActions;
    private Vector2 moveInput;
    private Vector2 lookInput;
    private Transform mainCameraTransform;
    private float lastPushTime;

    public Vector2 LookInput => lookInput;
    public bool IsSprinting => isSprinting;
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;

    private readonly NetworkVariable<FixedString64Bytes> networkPlayerName = new NetworkVariable<FixedString64Bytes>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> isLobbyStarted = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    #endregion
    #region Network Initialization

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody>();
        playerCollider = GetComponent<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (playerRigidbody == null)
            playerRigidbody = GetComponent<Rigidbody>();

        if (playerCollider == null)
            playerCollider = GetComponent<Collider>();

        if (playerRigidbody != null)
        {
            playerRigidbody.constraints = RigidbodyConstraints.FreezeRotation;
            playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            playerRigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
            playerRigidbody.isKinematic = !IsOwner;
        }

        if (cameraTarget == null)
        {
            cameraTarget = transform.Find("CameraTarget");
            if (cameraTarget == null)
                cameraTarget = transform;
        }

        if (playerNameCanvas == null)
            playerNameCanvas = GetComponentInChildren<Canvas>(true);

        if (playerNameText == null && playerNameCanvas != null)
            playerNameText = playerNameCanvas.GetComponentInChildren<TextMeshProUGUI>(true);

        networkPlayerName.OnValueChanged += HandlePlayerNameChanged;
        if (!networkPlayerName.Value.IsEmpty)
            SetPlayerNameUI(networkPlayerName.Value.ToString());
        else
            SetPlayerNameUI($"Player {OwnerClientId + 1}");

        if (IsOwner && playerNameCanvas != null)
            playerNameCanvas.gameObject.SetActive(false);

        if (IsOwner)
        {
            inputActions = new PlayerInputActions();

            inputActions.Player.Move.performed += OnMovePerformed;
            inputActions.Player.Move.canceled += OnMoveCanceled;

            inputActions.Player.Look.performed += OnLookPerformed;
            inputActions.Player.Look.canceled += OnLookCanceled;

            inputActions.Player.Sprint.performed += OnSprintPerformed;
            inputActions.Player.Sprint.canceled += OnSprintCanceled;

            inputActions.Player.Jump.performed += OnJumpPerformed;

            inputActions.Enable();
            SetupCinemachineCamera();
        }

        isLobbyStarted.OnValueChanged += OnLobbyStartedChanged;
        if (isLobbyStarted.Value)
            OnLobbyStartedChanged(false, true);
    }

    #endregion
    #region Input Handlers

    private void OnMovePerformed(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    private void OnMoveCanceled(InputAction.CallbackContext context)
    {
        moveInput = Vector2.zero;
    }

    private void OnLookPerformed(InputAction.CallbackContext context)
    {
        lookInput = context.ReadValue<Vector2>();
    }

    private void OnLookCanceled(InputAction.CallbackContext context)
    {
        lookInput = Vector2.zero;
    }

    private void OnSprintPerformed(InputAction.CallbackContext context)
    {
        isSprinting = true;
    }

    private void OnSprintCanceled(InputAction.CallbackContext context)
    {
        isSprinting = false;
    }

    private void OnJumpPerformed(InputAction.CallbackContext context)
    {
        if (!IsOwner)
            return;

        if (isGrounded)
            jumpRequested = true;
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
        if (!IsOwner)
            return;

        float cameraYaw = (mainCameraTransform != null) ? mainCameraTransform.eulerAngles.y : transform.eulerAngles.y;

        CheckGrounded();
        HandleMovement(cameraYaw);
        HandleRotation(cameraYaw);
        HandleJump();
    }

    private void HandleRotation(float cameraYaw)
    {
        Quaternion targetRotation = Quaternion.Euler(0f, cameraYaw, 0f);
        playerRigidbody.MoveRotation(targetRotation);
    }

    private void HandleMovement(float cameraYaw)
    {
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

        float currentSpeed = isSprinting ? sprintSpeed : walkSpeed;
        Vector3 targetVelocity = relativeMovement * currentSpeed;

        if (playerRigidbody != null)
            playerRigidbody.linearVelocity = new Vector3(targetVelocity.x, playerRigidbody.linearVelocity.y, targetVelocity.z);
    }

    private void HandleJump()
    {
        if (!jumpRequested)
            return;

        jumpRequested = false;

        if (!isGrounded)
            return;

        playerRigidbody.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
    }

    private void CheckGrounded()
    {
        if (playerCollider == null)
        {
            isGrounded = false;
            return;
        }

        Vector3 origin = playerCollider.bounds.center;
        float castDistance = (playerCollider.bounds.extents.y) + groundCheckDistance;

        isGrounded = Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out _, castDistance, groundLayerMask, QueryTriggerInteraction.Ignore);
    }

    #endregion
    #region Physical Pushing & Collision

    private void OnCollisionStay(Collision collision)
    {
        if (!IsOwner || moveInput == Vector2.zero)
            return;

        if (Time.time < lastPushTime + pushInterval)
            return;

        NetworkObject targetNetObj = collision.gameObject.GetComponentInParent<NetworkObject>() ?? collision.gameObject.GetComponent<NetworkObject>();
        if (targetNetObj == null || targetNetObj == NetworkObject)
            return;

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable) && carryable.IsCarried)
            return;

        Vector3 pushDirection = transform.forward;
        if (collision.contacts.Length > 0)
        {
            Vector3 contactNormal = -collision.contacts[0].normal;
            contactNormal.y = 0f;
            if (contactNormal.sqrMagnitude > 0.01f)
                pushDirection = contactNormal.normalized;
        }

        float currentSpeed = isSprinting ? sprintSpeed : walkSpeed;
        Vector3 pushForce = pushDirection * (currentSpeed * pushForceMultiplier);

        lastPushTime = Time.time;

        if (IsServer)
        {
            Rigidbody targetRb = targetNetObj.GetComponent<Rigidbody>();
            if (targetRb != null && !targetRb.isKinematic)
                targetRb.AddForce(pushForce, ForceMode.Force);
        }
        else
            PushObjectServerRpc(targetNetObj.NetworkObjectId, pushForce);
    }

    [ServerRpc]
    private void PushObjectServerRpc(ulong targetObjectId, Vector3 force, ServerRpcParams rpcParams = default)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetObjectId, out var targetNetObj))
            return;

        float distance = Vector3.Distance(transform.position, targetNetObj.transform.position);
        if (distance > 6f)
            return;

        if (targetNetObj.TryGetComponent<Carryable>(out var carryable) && carryable.IsCarried)
            return;

        if (targetNetObj.TryGetComponent<Rigidbody>(out var targetRb) && !targetRb.isKinematic)
            targetRb.AddForce(force, ForceMode.Force);
    }

    #endregion
    #region Cinemachine Camera

    private void SetupCinemachineCamera()
    {
        if (!IsOwner)
            return;

        CinemachineCamera cinemachineCam = Object.FindFirstObjectByType<CinemachineCamera>();
        if (cinemachineCam != null && cameraTarget != null)
        {
            cinemachineCam.Target.TrackingTarget = cameraTarget;
            cinemachineCam.Follow = cameraTarget;
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
            mainCameraTransform = mainCam.transform;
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
        if (playerNameCanvas == null)
            return;

        Camera mainCam = Camera.main;
        if (mainCam != null)
            playerNameCanvas.transform.rotation = mainCam.transform.rotation;
    }

    private void UpdateNameVisibility()
    {
        if (IsOwner || playerNameCanvas == null)
            return;

        NetworkObject localPlayerObject = NetworkManager.Singleton?.SpawnManager?.GetLocalPlayerObject();
        if (localPlayerObject == null)
        {
            playerNameCanvas.gameObject.SetActive(false);
            return;
        }

        float distance = Vector3.Distance(localPlayerObject.transform.position, transform.position);
        playerNameCanvas.gameObject.SetActive(distance <= nameVisibilityRange);
    }

    #endregion
    #region Lobby

    public void RequestStartGame()
    {
        bool isHostOrServer = (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer)) || IsHost || IsServer;

        if (!isHostOrServer)
            return;

        isLobbyStarted.Value = true;
    }

    private void OnLobbyStartedChanged(bool previousValue, bool newValue)
    {
        if (newValue)
        {
            if (MultiplayerUIController.Instance != null)
                MultiplayerUIController.Instance.HideAllPanels();
        }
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
        if (inputActions != null)
        {
            inputActions.Player.Move.performed -= OnMovePerformed;
            inputActions.Player.Move.canceled -= OnMoveCanceled;
            inputActions.Player.Look.performed -= OnLookPerformed;
            inputActions.Player.Look.canceled -= OnLookCanceled;
            inputActions.Player.Sprint.performed -= OnSprintPerformed;
            inputActions.Player.Sprint.canceled -= OnSprintCanceled;
            inputActions.Player.Jump.performed -= OnJumpPerformed;

            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }

        networkPlayerName.OnValueChanged -= HandlePlayerNameChanged;
        isLobbyStarted.OnValueChanged -= OnLobbyStartedChanged;
        base.OnNetworkDespawn();
    }

    #endregion
}