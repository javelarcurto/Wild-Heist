using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class PlayerNameController : NetworkBehaviour
{
    #region References & Settings

    [Header("Visibility Settings")]
    [SerializeField] private float nameVisibilityRange = 10f;
    [SerializeField] private float nameFullVisibilityDistance = 5f;
    [SerializeField] private float fadeSpeed = 8f;

    [Header("UI References")]
    [SerializeField] private Canvas playerNameCanvas;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private CanvasGroup playerNameCanvasGroup;

    private PlayerNetworkController networkController;
    private Transform localPlayerTransform;

    private readonly NetworkVariable<FixedString64Bytes> networkPlayerName = new NetworkVariable<FixedString64Bytes>(default,  NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    #endregion
    #region Lifecycle

    private void Awake()
    {
        networkController = GetComponent<PlayerNetworkController>();
        if (networkController == null)
            networkController = GetComponentInParent<PlayerNetworkController>();

        if (playerNameCanvas == null)
            playerNameCanvas = GetComponent<Canvas>();
            
        if (playerNameCanvas == null)
            playerNameCanvas = GetComponentInChildren<Canvas>(true);

        if (playerNameCanvas != null)
        {
            if (playerNameText == null)
                playerNameText = playerNameCanvas.GetComponentInChildren<TextMeshProUGUI>(true);

            if (playerNameCanvasGroup == null)
                playerNameCanvasGroup = playerNameCanvas.GetComponent<CanvasGroup>();

            if (playerNameCanvasGroup == null)
                playerNameCanvasGroup = playerNameCanvas.gameObject.AddComponent<CanvasGroup>();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        networkPlayerName.OnValueChanged += HandlePlayerNameChanged;

        if (!networkPlayerName.Value.IsEmpty)
            SetPlayerNameUI(networkPlayerName.Value.ToString());

        else if (IsControlled)
            SetPlayerNameUI($"Player {ControllingClientId + 1}");

        else
            SetPlayerNameUI(string.Empty);

        UpdateLocalPlayerReference();
        SetInitialVisibility();
    }

    public override void OnNetworkDespawn()
    {
        networkPlayerName.OnValueChanged -= HandlePlayerNameChanged;
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        UpdateBillboard();
        UpdateNameVisibility();
    }

    #endregion

    #region Properties

    private bool IsControlled
    {
        get
        {
            return networkController != null && networkController.IsControlled;
        }
    }

    private bool IsLocallyControlled
    {
        get
        {
            return networkController != null && networkController.IsLocallyControlled;
        }
    }

    private ulong ControllingClientId
    {
        get
        {
            if (networkController != null)
                return networkController.ControllingClientId;

            return ulong.MaxValue;
        }
    }

    #endregion
    #region Name Visibility

    private void UpdateNameVisibility()
    {
        if (playerNameCanvas == null || playerNameCanvasGroup == null)
            return;

        if (IsLocallyControlled || !IsControlled)
        {
            SetTargetAlpha(0f);
            return;
        }

        if (localPlayerTransform == null)
            UpdateLocalPlayerReference();

        if (localPlayerTransform == null)
        {
            SetTargetAlpha(0f);
            return;
        }

        Vector3 currentPosition = networkController != null ? networkController.transform.position : transform.position;
        float distance = Vector3.Distance(localPlayerTransform.position, currentPosition);
        float targetAlpha = CalculateVisibilityAlpha(distance);

        SetTargetAlpha(targetAlpha);
    }

    private float CalculateVisibilityAlpha(float distance)
    {
        if (distance >= nameVisibilityRange) return 0f;
        if (distance <= nameFullVisibilityDistance) return 1f;

        float alpha = Mathf.InverseLerp(nameVisibilityRange, nameFullVisibilityDistance, distance);
        return Mathf.SmoothStep(0f, 1f, alpha);
    }

    private void SetTargetAlpha(float targetAlpha)
    {
        playerNameCanvasGroup.alpha = Mathf.MoveTowards(playerNameCanvasGroup.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
    }

    private void SetInitialVisibility()
    {
        if (playerNameCanvasGroup == null) return;

        if (IsLocallyControlled || !IsControlled)
            playerNameCanvasGroup.alpha = 0f;
        else
            playerNameCanvasGroup.alpha = 0f;
    }

    #endregion
    #region Network & Local Control

    private void UpdateLocalPlayerReference()
    {
        if (PlayerController.LocalInstance != null)
        {
            localPlayerTransform = PlayerController.LocalInstance.transform;
            return;
        }

        if (NetworkManager.Singleton == null || NetworkManager.Singleton.SpawnManager == null)
            return;

        NetworkObject localPlayerObject =
            NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();

        if (localPlayerObject != null)
            localPlayerTransform = localPlayerObject.transform;
    }

    public void OnControllingClientChanged(ulong current, ulong localClientId)
    {
        if (playerNameCanvasGroup != null && current == localClientId && current != ulong.MaxValue)
            playerNameCanvasGroup.alpha = 0f;

        if (networkPlayerName.Value.IsEmpty)
        {
            if (current != ulong.MaxValue)
                SetPlayerNameUI($"Player {current + 1}");
            else
                SetPlayerNameUI(string.Empty);
        }
    }

    #endregion
    #region Player Name

    public void SetPlayerNameServer(string name)
    {
        if (!IsServer)
            return;

        networkPlayerName.Value = new FixedString64Bytes(name);
        SetPlayerNameUI(name);
    }

    private void HandlePlayerNameChanged(FixedString64Bytes previous, FixedString64Bytes current)
    {
        SetPlayerNameUI(current.ToString());
    }

    private void SetPlayerNameUI(string name)
    {
        if (playerNameText != null)
            playerNameText.text = name;
    }

    #endregion
    #region Billboard

    private void UpdateBillboard()
    {
        if (playerNameCanvas == null) return;

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
            playerNameCanvas.transform.rotation = mainCamera.transform.rotation;
    }

    #endregion
}