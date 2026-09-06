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

    [Header("Settings")]
    [SerializeField] private float speed = 40f;
    [SerializeField] private float nameVisibilityRange = 8f;

    [Header("Target References")]
    [SerializeField] private Transform cameraTarget;

    [Header("UI References")]
    [SerializeField] private Canvas playerNameCanvas;
    [SerializeField] private TextMeshProUGUI playerNameText;

    private PlayerInputActions inputActions;
    private Vector2 moveInput;
    private Vector2 lookInput;
    private Transform mainCameraTransform;
    public Vector2 LookInput => lookInput;

    private readonly NetworkVariable<FixedString64Bytes> networkPlayerName = new NetworkVariable<FixedString64Bytes>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> isLobbyStarted = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    #endregion
    #region Network Initialization

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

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

            inputActions.Player.Move.performed += context => moveInput = context.ReadValue<Vector2>();
            inputActions.Player.Move.canceled += context => moveInput = Vector2.zero;

            inputActions.Player.Look.performed += context => lookInput = context.ReadValue<Vector2>();
            inputActions.Player.Look.canceled += context => lookInput = Vector2.zero;

            inputActions.Enable();
            SetupCinemachineCamera();
        }

        isLobbyStarted.OnValueChanged += OnLobbyStartedChanged;
        if (isLobbyStarted.Value)
            OnLobbyStartedChanged(false, true);
    }

    #endregion
    #region Movement & Update

    private void Update()
    {
        UpdateBillboard();
        UpdateNameVisibility();

        if (!IsOwner)
            return;

        HandleRotation();
        HandleMovement();
    }

    private void HandleRotation()
    {
        if (mainCameraTransform == null)
        {
            SetupCinemachineCamera();
            if (mainCameraTransform == null)
                return;
        }

        float cameraYaw = mainCameraTransform.eulerAngles.y;
        transform.rotation = Quaternion.Euler(0f, cameraYaw, 0f);
    }

    private void HandleMovement()
    {
        if (mainCameraTransform == null)
        {
            Vector3 movement = new Vector3(moveInput.x, 0f, moveInput.y);
            transform.position += movement * speed * Time.deltaTime;
            return;
        }

        Vector3 cameraForward = mainCameraTransform.forward;
        cameraForward.y = 0f;
        cameraForward.Normalize();

        Vector3 cameraRight = mainCameraTransform.right;
        cameraRight.y = 0f;
        cameraRight.Normalize();

        Vector3 relativeMovement = cameraRight * moveInput.x + cameraForward * moveInput.y;
        transform.position += relativeMovement * speed * Time.deltaTime;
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