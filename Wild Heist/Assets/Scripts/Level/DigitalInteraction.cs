using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

public class DigitalInteraction : NetworkBehaviour, IHackTarget
{
    private NetworkVariable<bool> isInteractable = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public bool CanReceiveHack => isInteractable.Value;
    [SerializeField] protected UnityEvent onInteracted;

    #region Hack

    public void ApplyHack(GameObject hacker)
    {
        if (isInteractable.Value)
        {
            onInteracted.Invoke();
        }
    }

    public void SwitchInteractable(bool value)
    {
        isInteractable.Value = value;
    }

    #endregion
}
