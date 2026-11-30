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
    private bool isHoldingJump;
    private bool jumpRequested;
    private bool isInputBlocked;

    private bool isAttack;
    public bool IsAttack =>!isInputBlocked;

    public Vector2 MoveInput => isInputBlocked || IsPlayerImprisoned ? Vector2.zero : moveInput;
    public bool IsSprinting => !isInputBlocked && !IsPlayerImprisoned && isSprinting;
    public bool IsSneak => !isInputBlocked && !IsPlayerImprisoned && isSneak;
    public bool IsInputBlocked => isInputBlocked;
    public bool IsHide => !isInputBlocked && !IsPlayerImprisoned && isHide;
    public bool IsHoldingJump => !isInputBlocked && !IsPlayerImprisoned && isHoldingJump;

    private PlayerInventory playerInventory;
    private PlayerCarry playerCarry;
    private PlayerDrag playerDrag;
    private PlayerController playerController;
    private PlayerInfiltrator playerInfiltrator;

    private bool IsPlayerImprisoned =>
        playerController != null && playerController.IsImprisoned;

    #endregion
    #region Public API

    public void EnableInput()
    {
        if (inputActions != null)
            return;

        inputActions = new PlayerInputActions();
        PlayerInputBindings.Register(inputActions);

        inputActions.Player.Move.performed += OnMovePerformed;
        inputActions.Player.Move.canceled += OnMoveCanceled;

        inputActions.Player.Sprint.performed += OnSprintPerformed;
        inputActions.Player.Sprint.canceled += OnSprintCanceled;

        inputActions.Player.Sneak.performed += OnSneakPerformed;
        inputActions.Player.Sneak.canceled += OnSneakCanceled;

        inputActions.Player.Hide.performed += OnHidePerformed;
        inputActions.Player.Hide.canceled+= OnHideCanceled;


        inputActions.Player.Jump.performed += OnJumpPerformed;
        inputActions.Player.Jump.canceled += OnJumpCanceled;

        inputActions.Player.Attack.performed += OnAttackPerformed;
        inputActions.Player.Attack.canceled += OnAttackCanceled;

        if (playerInventory == null)
            playerInventory = GetComponent<PlayerInventory>();

        if (playerCarry == null)
            playerCarry = GetComponent<PlayerCarry>();

        if (playerDrag == null)
            playerDrag = GetComponent<PlayerDrag>();

        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        if (playerInfiltrator == null)
            playerInfiltrator = GetComponent<PlayerInfiltrator>();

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
            inputActions.Player.Jump.canceled -= OnJumpCanceled;

            inputActions.Player.Attack.performed -= OnAttackPerformed;
            inputActions.Player.Attack.canceled -= OnAttackCanceled;

            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }

        ResetInputValues();
    }

    private void Update()
    {
        if (isInputBlocked || IsPlayerImprisoned)
            return;

        if (inputActions != null)
        {
            if (inputActions.Player.InventorySlot1.WasPressedThisFrame())
                SelectInventorySlot(0);

            else if (inputActions.Player.InventorySlot2.WasPressedThisFrame())
                SelectInventorySlot(1);

            else if (inputActions.Player.InventorySlot3.WasPressedThisFrame())
                SelectInventorySlot(2);

            else if (inputActions.Player.DisguiseSlot.WasPressedThisFrame())
                CycleDisguise();

            else if (inputActions.Player.Drop.WasPressedThisFrame())
                DropItem();
        }
    }

    private void DropItem()
    {
        if (playerDrag == null)
            playerDrag = GetComponent<PlayerDrag>();

        if (playerDrag != null && playerDrag.IsDragging)
        {
            playerDrag.Drop();
            return;
        }

        if (playerCarry == null)
            playerCarry = GetComponent<PlayerCarry>();

        if (playerCarry != null && playerCarry.IsCarrying())
        {
            playerCarry.Drop();
            return;
        }

        DropInventorySlot();
    }

    private void SelectInventorySlot(int slotIndex)
    {
        if (playerInventory == null)
            playerInventory = GetComponent<PlayerInventory>();

        if (playerInventory != null)
            playerInventory.SelectSlot(slotIndex);
    }

    private void CycleDisguise()
    {
        if (playerInfiltrator == null)
            playerInfiltrator = GetComponent<PlayerInfiltrator>();

        if (playerInfiltrator != null)
            playerInfiltrator.CycleNextDisguise();
    }

    private void DropInventorySlot()
    {
        if (playerInventory == null)
            playerInventory = GetComponent<PlayerInventory>();

        if (playerInventory != null)
            playerInventory.DropSelectedItem();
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
        if (isInputBlocked || IsPlayerImprisoned || !jumpRequested)
            return false;

        jumpRequested = false;
        return true;
    }
    public bool ConsumeAttack()
    {
        if (isInputBlocked || IsPlayerImprisoned || !isAttack)
            return false;

        isAttack = false;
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
        isHoldingJump = true;
    }
    private void OnJumpCanceled(InputAction.CallbackContext context)
    {
        isHoldingJump = false;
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

private void OnAttackPerformed(InputAction.CallbackContext context)
    {
        if (isInputBlocked) return;
        isAttack = true;
    }
    
    private void OnAttackCanceled(InputAction.CallbackContext context)
    {
        isAttack = false;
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