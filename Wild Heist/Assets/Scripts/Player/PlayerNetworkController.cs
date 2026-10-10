using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class PlayerNetworkController : NetworkBehaviour
{
    #region Properties

    private readonly NetworkVariable<ulong> controllingClientId = new NetworkVariable<ulong>(ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public ulong ControllingClientId => controllingClientId.Value;
    public bool IsControlled => controllingClientId.Value != ulong.MaxValue;
    public bool IsLocallyControlled => controllingClientId.Value != ulong.MaxValue && NetworkManager.Singleton != null && controllingClientId.Value == NetworkManager.Singleton.LocalClientId;

    #endregion
    #region References & Lifecycle

    private Rigidbody playerRigidbody;
    private PlayerController playerController;
    private PlayerNameController playerNameController;
    private PlayerInteraction playerInteraction;
    private PlayerClimb playerClimb;

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody>();
        playerController = GetComponent<PlayerController>();

        playerNameController = GetComponent<PlayerNameController>();
        if (playerNameController == null)
            playerNameController = GetComponentInChildren<PlayerNameController>(true);

        playerInteraction = GetComponent<PlayerInteraction>();
        playerClimb = GetComponent<PlayerClimb>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (playerRigidbody != null)
        {
            playerRigidbody.constraints = RigidbodyConstraints.FreezeRotation;
            playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            playerRigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        controllingClientId.OnValueChanged += HandleControllingClientChanged;

        if (IsLocallyControlled)
            InitializeAsLocalPlayer();
        else
            CleanupLocalPlayer();
    }

    public override void OnNetworkDespawn()
    {
        controllingClientId.OnValueChanged -= HandleControllingClientChanged;

        CleanupLocalPlayer();
        base.OnNetworkDespawn();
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

    #endregion
    #region Controlling Client

    private void HandleControllingClientChanged(ulong prev, ulong current)
    {
        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;

        if (current == localClientId && current != ulong.MaxValue)
            InitializeAsLocalPlayer();
        else
            CleanupLocalPlayer();

        if (playerNameController != null)
            playerNameController.OnControllingClientChanged(current, localClientId);
    }

    public void SetControllingClientServer(ulong clientId)
    {
        if (IsServer)
            controllingClientId.Value = clientId;
    }

    #endregion
    #region Local Control

    public void InitializeAsLocalPlayer()
    {
        if (playerController != null)
            PlayerController.LocalInstance = playerController;

        if (playerRigidbody != null)
            playerRigidbody.isKinematic = false;

        if (playerInteraction != null)
            playerInteraction.EnableInput();

        if (playerClimb != null)
            playerClimb.EnableInput();

        if (playerController != null)
            playerController.OnLocalPlayerInitialized();

        MouseConfinementManager.SetGameplayActive(true);
    }

    public void CleanupLocalPlayer()
    {
        if (playerController != null && PlayerController.LocalInstance == playerController)
            PlayerController.LocalInstance = null;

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

        if (playerInteraction != null)
            playerInteraction.DisableInput();

        if (playerClimb != null)
            playerClimb.DisableInput();

        if (playerController != null)
            playerController.OnLocalPlayerCleanedUp();

        MouseConfinementManager.SetGameplayActive(false);
    }

    public void ForceLocalControl() => InitializeAsLocalPlayer();
    public void ForceReleaseLocalControl() => CleanupLocalPlayer();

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

        if (playerController != null)
            playerController.OnTeleported();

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
}