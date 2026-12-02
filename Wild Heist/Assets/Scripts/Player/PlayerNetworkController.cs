using System.Collections;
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
    private bool isLocalPlayerInitialized;
    private bool hasSpawnPose;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;

    public bool IsLocalPlayerInitialized => isLocalPlayerInitialized;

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
            UpdatePhysicsState();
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
        isLocalPlayerInitialized = true;

        if (playerController != null)
            PlayerController.LocalInstance = playerController;

        UpdatePhysicsState();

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
        if (isLocalPlayerInitialized)
        {
            isLocalPlayerInitialized = false;

            if (playerController != null && PlayerController.LocalInstance == playerController)
                PlayerController.LocalInstance = null;

            if (playerInteraction != null)
                playerInteraction.DisableInput();

            if (playerClimb != null)
                playerClimb.DisableInput();

            if (playerController != null)
                playerController.OnLocalPlayerCleanedUp();

            MouseConfinementManager.SetGameplayActive(false);
        }

        UpdatePhysicsState();
    }

    public void UpdatePhysicsState()
    {
        if (playerRigidbody == null)
            return;

        if (playerController != null && playerController.IsImprisoned)
        {
            playerRigidbody.isKinematic = true;
            return;
        }

        if (IsLocallyControlled)
        {
            playerRigidbody.isKinematic = false;
            playerRigidbody.useGravity = true;
        }
        else if (IsServer && !IsControlled)
        {
            playerRigidbody.isKinematic = false;
            playerRigidbody.useGravity = true;
        }
        else
            playerRigidbody.isKinematic = true;
    }

    public void SetVelocity(Vector3 linearVelocity, Vector3 angularVelocity)
    {
        if (playerRigidbody != null)
        {
            if (playerRigidbody.isKinematic)
                playerRigidbody.isKinematic = false;

            playerRigidbody.linearVelocity = linearVelocity;
            playerRigidbody.angularVelocity = angularVelocity;
        }
    }

    public void ForceLocalControl() => InitializeAsLocalPlayer();
    public void ForceReleaseLocalControl() => CleanupLocalPlayer();

    #endregion
    #region Spawn Pose

    /// <summary>Server: deve ser chamado antes de <c>SpawnAsPlayerObject</c>; a pose viaja dentro do próprio payload de spawn, não em um RPC posterior.</summary>
    public void SetSpawnPoseServer(Vector3 position, Quaternion rotation)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
        {
            Debug.LogError($"[{nameof(PlayerNetworkController)}] {nameof(SetSpawnPoseServer)} can only run on the server.");
            return;
        }

        spawnPosition = position;
        spawnRotation = rotation;
        hasSpawnPose = true;
        transform.SetPositionAndRotation(position, rotation);
    }

    protected override void OnSynchronize<T>(ref BufferSerializer<T> serializer)
    {
        serializer.SerializeValue(ref hasSpawnPose);

        if (hasSpawnPose)
        {
            serializer.SerializeValue(ref spawnPosition);
            serializer.SerializeValue(ref spawnRotation);

            if (serializer.IsReader)
                transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        }

        base.OnSynchronize(ref serializer);
    }

    protected override void OnNetworkPostSpawn()
    {
        base.OnNetworkPostSpawn();

        if (!hasSpawnPose)
            return;

        ResetVelocity();

        if (TryGetComponent<NetworkTransform>(out var netTransform) && netTransform.CanCommitToTransform)
            netTransform.Teleport(spawnPosition, spawnRotation, transform.localScale);

        LogPoseAfterSpawn("PostSpawn");

        if (IsServer)
            StartCoroutine(ClearSpawnPoseDelayed());
        else
            hasSpawnPose = false;

        if (IsOwner)
            StartCoroutine(EnforceSpawnPoseOnOwner(spawnPosition, spawnRotation));
    }

    private IEnumerator ClearSpawnPoseDelayed()
    {
        yield return new WaitForSeconds(2f);
        hasSpawnPose = false;
    }

    /// <summary>Owner: durante a janela inicial, desfaz deslocamento indevido em X/Z da pose de spawn; queda em Y por gravidade é ignorada.</summary>
    private IEnumerator EnforceSpawnPoseOnOwner(Vector3 position, Quaternion rotation)
    {
        const float windowSeconds = 1.5f;
        const float maxDeviation = 35f;

        float startTime = Time.time;
        bool logged = false;

        while (Time.time - startTime < windowSeconds)
        {
            yield return new WaitForFixedUpdate();

            Vector3 delta = transform.position - position;
            if (delta.x * delta.x + delta.z * delta.z <= maxDeviation * maxDeviation)
                continue;

            if (!logged)
            {
                logged = true;
                LogSpawnPoseDeviation(Time.time - startTime, position);
            }

            ApplyPoseOnOwner(position, rotation);
        }
    }

    private void ApplyPoseOnOwner(Vector3 position, Quaternion rotation)
    {
        if (playerRigidbody != null)
        {
            bool wasKinematic = playerRigidbody.isKinematic;
            playerRigidbody.isKinematic = true;
            playerRigidbody.position = position;
            playerRigidbody.rotation = rotation;
            playerRigidbody.isKinematic = wasKinematic;
        }

        transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
        ResetVelocity();

        if (TryGetComponent<NetworkTransform>(out var netTransform) && netTransform.CanCommitToTransform)
            netTransform.Teleport(position, rotation, transform.localScale);
    }

    private void LogSpawnPoseDeviation(float elapsed, Vector3 expected)
    {
        string limbs = string.Empty;
        foreach (Rigidbody body in GetComponentsInChildren<Rigidbody>())
        {
            if (body != playerRigidbody)
                limbs += $" {body.name}={body.position}(kin={body.isKinematic})";
        }

        Debug.LogWarning($"[{nameof(PlayerNetworkController)}] Spawn pose deviated after {elapsed:0.000}s client={NetworkManager.LocalClientId} transform={transform.position} rb={(playerRigidbody != null ? playerRigidbody.position.ToString() : "null")} rbKinematic={(playerRigidbody != null && playerRigidbody.isKinematic)} controlling={controllingClientId.Value} expected={expected} horizontalDelta={Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(expected.x, expected.z)):0.00} verticalDelta={transform.position.y - expected.y:0.00} limbs:{limbs}");
    }

    private void LogPoseAfterSpawn(string label)
    {
        Debug.Log($"[{nameof(PlayerNetworkController)}] {label} client={NetworkManager.LocalClientId} owner={OwnerClientId} isOwner={IsOwner} pos={transform.position} expected={spawnPosition} scene='{gameObject.scene.name}'.");
    }

    #endregion
    #region Teleport

    /// <summary>Server: fixa a pose no próprio servidor e só então avisa os clientes, para que o estado replicado nunca parta de uma pose antiga.</summary>
    public void TeleportServer(Vector3 position, Quaternion rotation)
    {
        if (!IsServer)
        {
            Debug.LogError($"[{nameof(PlayerNetworkController)}] {nameof(TeleportServer)} can only run on the server.");
            return;
        }

        ResetVelocity();
        transform.SetPositionAndRotation(position, rotation);
        TeleportClientRpc(position, rotation);
    }

    [ClientRpc]
    public void TeleportClientRpc(Vector3 position, Quaternion rotation)
    {
        ResetVelocity();

        if (playerController != null)
            playerController.OnTeleported();

        if (TryGetComponent<NetworkTransform>(out var netTransform))
        {
            if (netTransform.CanCommitToTransform)
                netTransform.Teleport(position, rotation, transform.localScale);
            else if (!IsSpawned || IsServer)
                transform.SetPositionAndRotation(position, rotation);
        }
        else
            transform.SetPositionAndRotation(position, rotation);
    }

    private void ResetVelocity()
    {
        if (playerRigidbody != null && !playerRigidbody.isKinematic)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }
    }

    #endregion
}