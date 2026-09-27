using Unity.Services.Lobbies.Models;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    #region State & Properties

    private PlayerInputActions inputActions;
    private Vector2 moveInput;
    private bool isSprinting;
    private bool isSneak;
    private bool isHide;
    private bool jumpRequested;
    private bool isInputBlocked;

    public Vector2 MoveInput => isInputBlocked ? Vector2.zero : moveInput;
    public bool IsSprinting => !isInputBlocked && isSprinting;
    public bool IsSneak => !isInputBlocked && isSneak;
    public bool IsInputBlocked => isInputBlocked;

    public bool IsHide => !isInputBlocked && isHide;

    #endregion
    #region Public API

    public void EnableInput()
    {
        if (inputActions != null)
            return;

        inputActions = new PlayerInputActions();

        inputActions.Player.Move.performed += OnMovePerformed;
        inputActions.Player.Move.canceled += OnMoveCanceled;

        inputActions.Player.Sprint.performed += OnSprintPerformed;
        inputActions.Player.Sprint.canceled += OnSprintCanceled;

        inputActions.Player.Sneak.performed += OnSneakPerformed;
        inputActions.Player.Sneak.canceled += OnSneakCanceled;

        inputActions.Player.Hide.performed += OnHidePerformed;
        inputActions.Player.Hide.canceled+= OnHideCanceled;


        inputActions.Player.Jump.performed += OnJumpPerformed;

        inputActions.Enable();
    }

    public void DisableInput()
    {
        if (inputActions != null)
        {
            inputActions.Player.Move.performed -= OnMovePerformed;
            inputActions.Player.Move.canceled -= OnMoveCanceled;

            inputActions.Player.Sprint.performed -= OnSprintPerformed;
            inputActions.Player.Sprint.canceled -= OnSprintCanceled;

            inputActions.Player.Sneak.performed -= OnSneakPerformed;
            inputActions.Player.Sneak.canceled -= OnSneakCanceled;

            inputActions.Player.Hide.performed -= OnHidePerformed;
            inputActions.Player.Hide.canceled -= OnHideCanceled;

            inputActions.Player.Jump.performed -= OnJumpPerformed;

            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }

        ResetInputValues();
    }

    public void SetInputBlocked(bool blocked)
    {
        isInputBlocked = blocked;
        if (blocked)
            ResetInputValues();
    }
    public bool ConsumeHide()
    {
     if (isHide)
     {
            isHide = false;
            return true;
        }
        return false;
    }
    public bool ConsumeJump()
    {
        if (isInputBlocked || !jumpRequested)
            return false;

        jumpRequested = false;
        return true;
    }

    #endregion
    #region Input Callbacks

    private void OnMovePerformed(InputAction.CallbackContext context)
    {
        if (isInputBlocked) return;
        moveInput = context.ReadValue<Vector2>();
    }

    private void OnMoveCanceled(InputAction.CallbackContext context)
    {
        moveInput = Vector2.zero;
    }

    private void OnSprintPerformed(InputAction.CallbackContext context)
    {
        if (isInputBlocked) return;
        isSprinting = true;
    }

    private void OnSprintCanceled(InputAction.CallbackContext context)
    {
        isSprinting = false;
    }

    private void OnSneakPerformed(InputAction.CallbackContext context)
    {
        if (isInputBlocked) return;
        isSneak = true;
    }

    private void OnSneakCanceled(InputAction.CallbackContext context)
    {
        isSneak = false;
    }

    private void OnJumpPerformed(InputAction.CallbackContext context)
    {
        if (isInputBlocked) return;
        jumpRequested = true;
    }

    private void OnHidePerformed(InputAction.CallbackContext context)
    {
        if(isInputBlocked) return;
        isHide = true;
    }
        private void OnHideCanceled(InputAction.CallbackContext context)
    {
        if(isHide != false)
        isHide = false;
    }

    #endregion
    #region Helpers

    private void ResetInputValues()
    {
        moveInput = Vector2.zero;
        isSprinting = false;
        isSneak = false;
        jumpRequested = false;
    }

    private void OnDisable()
    {
        DisableInput();
    }

    #endregion
}