using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class DigitalPanel : NetworkBehaviour, IHackTarget
{
    public const int MinPasswordLength = 4;
    public const int MaxPasswordLength = 6;

    private readonly NetworkVariable<bool> isLocked = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Door")]
    [SerializeField] private DoorController targetDoor;
    [SerializeField] private Rigidbody doorRb;

    [Header("Password")]
    [Tooltip("Digits only. Length must be between 4 and 6.")]
    [SerializeField] private string password = "1234";

    public bool IsLocked => isLocked.Value;
    public int PasswordLength => password != null ? password.Length : 0;
    public bool CanReceiveHack => isLocked.Value;

    public event Action<bool> OnLockStateChanged;
    public event Action<bool> OnLocalPasswordResult;

    #region Lifecycle

    private void Awake()
    {
        if (targetDoor == null && doorRb != null)
            targetDoor = doorRb.GetComponent<DoorController>();

        if (targetDoor == null && doorRb == null)
            Debug.LogError($"[{nameof(DigitalPanel)}] '{name}' door unlinked. Assign Target Door or Door Rb.");

        if (!IsValidPassword(password))
            Debug.LogError($"[{nameof(DigitalPanel)}] '{name}' password must be {MinPasswordLength}-{MaxPasswordLength} digits.");
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isLocked.OnValueChanged += HandleLockStateChanged;
    }

    public override void OnNetworkDespawn()
    {
        isLocked.OnValueChanged -= HandleLockStateChanged;
        base.OnNetworkDespawn();
    }

    private void HandleLockStateChanged(bool previousValue, bool newValue)
    {
        OnLockStateChanged?.Invoke(newValue);
    }

    #endregion
    #region Password

    public void SubmitPassword(string attempt)
    {
        if (!isLocked.Value)
            return;

        SubmitPasswordRpc(new FixedString32Bytes(attempt ?? string.Empty));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitPasswordRpc(FixedString32Bytes attempt, RpcParams rpcParams = default)
    {
        if (!isLocked.Value)
            return;

        bool success = IsValidPassword(password) && attempt.ToString() == password;
        if (success)
            UnlockDoor();

        PasswordResultRpc(success, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void PasswordResultRpc(bool success, RpcParams rpcParams)
    {
        OnLocalPasswordResult?.Invoke(success);
    }

    private static bool IsValidPassword(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length < MinPasswordLength || value.Length > MaxPasswordLength)
            return false;

        for (int i = 0; i < value.Length; i++)
        {
            if (!char.IsDigit(value[i]))
                return false;
        }

        return true;
    }

    #endregion
    #region Hack

    public void ApplyHack(GameObject hacker)
    {
        UnlockDoor();
    }

    #endregion
    #region Unlock

    public void UnlockDoor()
    {
        if (!IsServer || !isLocked.Value)
            return;

        isLocked.Value = false;

        if (targetDoor != null)
            targetDoor.Unlock();

        else if (doorRb != null)
            doorRb.isKinematic = false;

        //TODO add digital conclude sound
    }

    #endregion
}
