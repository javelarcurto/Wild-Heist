using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Serialization;

public enum PlayerMoveMode
{
    Idle,
    Sneak,
    Walk,
    Run
}

public class PlayerController : NetworkBehaviour
{
    #region References & Settings

    [Header("Animations")]
    private int inputXHash = Animator.StringToHash("InputX");
    private int inputYHash = Animator.StringToHash("InputY");
    private int isDraggingHash = Animator.StringToHash("IsDragging");
    [SerializeField] private Animator animator;
    [SerializeField] private float animationDampTime = 0.1f;

    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 10f;
    [SerializeField] private float sprintSpeed = 20f;
    [SerializeField] private float sneakSpeed = 5f;

    [Header("Jump Settings")]
    [SerializeField] private float jumpForce = 7f;
    [SerializeField, Range(1f, 3f)] private float jumpReleaseVelocityMultiplier = 1f;
    [SerializeField] private float groundCheckDistance = 0.15f;
    [SerializeField] private float groundCheckRadius = 0.25f;

    
    [Header("Weight Settings")]
    private float maxItemWeight = 10f;
    private float minWeightSpeedMultiplier = 0.5f;

    [Header("Ground Layer")]
    [SerializeField] private LayerMask groundLayerMask;
    [Header("Hide Settings")]
    [Range(1, 4)]
    [SerializeField] private int animalHideIndex; // 1: Jaguar, 2: Parrot, 3: Opossum, 4: Anteater
    [SerializeField] private GameObject meshPlayer;
    [SerializeField] public Collider colHide;


    [Header("Hide Bool")]
    public  bool canHide { get; private set; } = false;
    public  bool isHidde { get; set; } = false;

    public bool hidePlayer ;

    [Header("Target References")]
    [SerializeField] private Transform cameraTarget;


    [Header("Character Carry Capacity")]
    [FormerlySerializedAs("weightCarried")]
    [SerializeField, Range(0, 5)] private int carryCapacity = 3;

    public int CarryCapacity => carryCapacity;
    public int weightCarried => carryCapacity;

    public bool CanCarry(float itemWeight)
    {
        if (carryCapacity <= 0)
            return false;

        return itemWeight <= (carryCapacity + 0.001f);
    }

    public bool CanCarryAdditionalWeight(float additionalWeight)
    {
        if (carryCapacity <= 0)
            return false;

        return GetTotalCarriedWeight() + additionalWeight <= (carryCapacity + 0.001f);
    }

    public bool CanCarry(Carryable carryable)
    {
        if (carryable == null)
            return false;

        return CanCarry(carryable.GetWeight());
    }

    [Header("Others")]
    private Rigidbody playerRigidbody;
    private Collider playerCollider;
    private IPlayerMovementOverride movementOverride;
    private bool isGrounded;
    private Transform mainCameraTransform;
    private float lastAppliedYaw = float.NaN;
    private const float RotationChangeThreshold = 0.01f;
    private float lastJumpTime = -10f;
    private bool isInputBlocked = false;
    private bool isHidden = false;
    private PlayerPushController pushController;
    private PlayerNetworkController networkController;
    private NetworkAnimator networkAnimator;
    private PlayerInputHandler inputHandler;
    private PlayerStamina playerStamina;
    private PlayerNameController nameController;
    private PlayerCarry playerCarry;
    private PlayerDrag playerDrag;
    private PlayerInventory playerInventory;
    private PlayerMoveMode currentMoveMode = PlayerMoveMode.Idle;
    private float airborneTime;
    private bool isPendingControlTransfer;
    private float pendingTransferTimestamp;
    private const float PendingTransferTimeoutSeconds = 1.0f;
    private readonly NetworkVariable<bool> isImprisoned = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private bool wasKinematicBeforeImprison;
    private bool hasStoredKinematicState;
    private Vector3 externalKnockbackVelocity;
    private float knockbackEndTime = -10f;
    private const float KnockbackDamping = 6f;

    public static PlayerController LocalInstance { get; set; }
    public bool IsInputBlocked => isInputBlocked;
    public bool IsImprisoned => isImprisoned.Value;
    public int AnimalHideIndex => animalHideIndex;
    public bool IsGrounded => isGrounded;
    public bool IsHidden => isHidden;
    public PlayerMoveMode CurrentMoveMode => currentMoveMode;

    public event System.Action<float> OnLanded;
    public static event System.Action<PlayerController, bool> OnAnyImprisonedChanged;
    public Vector2 MoveInput => inputHandler != null ? inputHandler.MoveInput : Vector2.zero;

    public ulong ControllingClientId => networkController != null ? networkController.ControllingClientId : ulong.MaxValue;
    public bool IsControlled => networkController != null && networkController.IsControlled;
    public bool IsLocallyControlled => networkController != null && networkController.IsLocallyControlled;


    [Header("Character Identity")]
    [SerializeField] private int characterId = -1;

    public int CharacterId
    {
        get => characterId;
        set => characterId = value;
    }

    #endregion
    #region Network Initialization & Ownership

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody>();
        playerCollider = GetComponent<Collider>();
        movementOverride = GetComponent<IPlayerMovementOverride>();
        pushController = GetComponent<PlayerPushController>();
        networkController = GetComponent<PlayerNetworkController>();
        networkAnimator = GetComponent<NetworkAnimator>();
        inputHandler = GetComponent<PlayerInputHandler>();
        playerStamina = GetComponent<PlayerStamina>();
        playerCarry = GetComponent<PlayerCarry>();
        playerDrag = GetComponent<PlayerDrag>();
        playerInventory = GetComponent<PlayerInventory>();
        nameController = GetComponent<PlayerNameController>();

        if (nameController == null)
            nameController = GetComponentInChildren<PlayerNameController>(true);

        if (animator == null)
        {
            if (networkAnimator != null && networkAnimator.Animator != null)
                animator = networkAnimator.Animator;
            else
                animator = GetComponentInChildren<Animator>();
        }

        EnsureInventoryComponents();
    }

    private void HandleAnimation()
    {
        if (animator == null) return;

        bool isDragging = playerDrag != null && playerDrag.IsDragging;
        animator.SetBool(isDraggingHash, isDragging);

        if (isDragging)
        {
            float pushPull = 0f;
            if (MoveInput.y > 0.2f)
                pushPull = 1f;
            else if (MoveInput.y < -0.2f)
                pushPull = -1f;

            animator.SetFloat(inputXHash, 0f, animationDampTime, Time.deltaTime);
            animator.SetFloat(inputYHash, pushPull, animationDampTime, Time.deltaTime);
            return;
        }

        Vector2 entrada = MoveInput;
        animator.SetFloat(inputXHash, entrada.x, animationDampTime, Time.deltaTime);
        animator.SetFloat(inputYHash, entrada.y, animationDampTime, Time.deltaTime);
    }

    private void TriggerAnimation(string triggerName)
    {
        if (networkAnimator != null && networkAnimator.IsSpawned && (IsOwner || IsServer))
        {
            networkAnimator.SetTrigger(triggerName);
            return;
        }

        if (animator != null)
            animator.SetTrigger(triggerName);
    }

    private void EnsureInventoryComponents()
    {
        if (GetComponent<PlayerInventory>() == null)
            gameObject.AddComponent<PlayerInventory>();

        if (GetComponent<PlayerHeldVisual>() == null)
            gameObject.AddComponent<PlayerHeldVisual>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (cameraTarget == null) cameraTarget = transform;
        isImprisoned.OnValueChanged += HandleImprisonedChanged;
        if (isImprisoned.Value) HandleImprisonedChanged(false, true);
    }

    public void SetImprisonedServer(bool imprisoned)
    {
        if (!IsServer)
            return;

        isImprisoned.Value = imprisoned;
    }

    private void HandleImprisonedChanged(bool previous, bool current)
    {
        ApplyImprisonedPhysics(current);
        OnAnyImprisonedChanged?.Invoke(this, current);

        if (CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen)
            CharacterSelectionUI.Instance.RefreshSlotsVisualState();

        if (!current || !IsLocallyControlled) return;

        if (movementOverride is PlayerClimb climb && climb.IsClimbing)
            climb.ExitClimb();

        if (TryGetComponent(out PlayerInteraction interaction))
            interaction.CancelHoldFromExternal();

        if (playerStamina != null)
        {
            playerStamina.SetSprinting(false);
            playerStamina.ResetSprintExhaustion();
        }

        if (animator != null)
        {
            animator.SetFloat(inputXHash, 0f);
            animator.SetFloat(inputYHash, 0f);
        }

        ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        if (AvailableCharacterManager.Instance != null && AvailableCharacterManager.Instance.HasAnyFreeCharacter(localClientId, CharacterId))
        {
            if (LootUI.Instance != null)
                LootUI.Instance.ShowNotification("Character captured! Select another to continue.");

            if (CharacterSelectionUI.Instance != null && !CharacterSelectionUI.Instance.IsOpen)
                CharacterSelectionUI.Instance.OpenUI();
        }
    }

    private void ApplyImprisonedPhysics(bool imprisoned)
    {
        if (playerRigidbody == null)
            return;

        if (imprisoned)
        {
            if (!hasStoredKinematicState)
            {
                wasKinematicBeforeImprison = playerRigidbody.isKinematic;
                hasStoredKinematicState = true;
            }

            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            playerRigidbody.isKinematic = true;
            return;
        }

        if (hasStoredKinematicState)
        {
            playerRigidbody.isKinematic = wasKinematicBeforeImprison;
            hasStoredKinematicState = false;
        }

        if (networkController != null)
            networkController.UpdatePhysicsState();
        else if (!playerRigidbody.isKinematic)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }
    }

    public void SetControllingClientServer(ulong clientId)
    {
        if (networkController != null)
            networkController.SetControllingClientServer(clientId);
    }

    public void OnLocalPlayerInitialized()
    {
        isPendingControlTransfer = false;

        if (inputHandler != null)
            inputHandler.EnableInput();

        SetupCinemachineCamera();
    }

    public void OnLocalPlayerCleanedUp()
    {
        isPendingControlTransfer = false;

        if (movementOverride != null)
            movementOverride.OnLocalControlLost();

        if (inputHandler != null)
            inputHandler.DisableInput();

        if (playerStamina != null)
        {
            playerStamina.SetSprinting(false);
            playerStamina.ResetSprintExhaustion();
        }

        if (animator != null)
        {
            animator.SetFloat(inputXHash, 0f);
            animator.SetFloat(inputYHash, 0f);
        }
    }

    public void OnTeleported()
    {
        lastAppliedYaw = float.NaN;
    }

    public void SetInputBlocked(bool blocked)
    {
        isInputBlocked = blocked;

        if (inputHandler != null)
            inputHandler.SetInputBlocked(blocked);

        MouseConfinementManager.SetInputBlocked(blocked);

        if (blocked)
        {
            if (playerStamina != null)
            {
                playerStamina.SetSprinting(false);
                playerStamina.ResetSprintExhaustion();
            }

            if (playerRigidbody != null && !playerRigidbody.isKinematic)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);
        }
    }

    #endregion
    #region Movement & Update
    private void Update()
    {
        if (!IsLocallyControlled)
            return;

        if (isPendingControlTransfer)
        {
            if (Time.unscaledTime - pendingTransferTimestamp < PendingTransferTimeoutSeconds)
                return;

            isPendingControlTransfer = false;
            SetInputBlocked(false);
        }

        HandleAnimation();
        HandleHideToggle();
    }
    private void FixedUpdate()
    {
        if (!IsLocallyControlled || isPendingControlTransfer)
        {
            if (IsServer && !IsControlled) CheckGrounded();

            return;
        }

        if (isImprisoned.Value)
        {
            currentMoveMode = PlayerMoveMode.Idle;

            if (playerStamina != null)
            {
                playerStamina.SetSprinting(false);
                playerStamina.ResetSprintExhaustion();
            }

            if (playerRigidbody != null && !playerRigidbody.isKinematic)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);

            return;
        }

        float cameraYaw = (mainCameraTransform != null) ? mainCameraTransform.eulerAngles.y : transform.eulerAngles.y;

        if (movementOverride != null && movementOverride.IsOverridingMovement)
        {
            currentMoveMode = PlayerMoveMode.Idle;

            if (playerStamina != null)
            {
                playerStamina.SetSprinting(false);
                playerStamina.ResetSprintExhaustion();
            }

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
        ApplyJumpReleaseCut();
        HandleMovement(cameraYaw);
        HandleRotation(cameraYaw);
        ClampUnintendedUpwardVelocity();
    }

    private void HandleRotation(float cameraYaw)
    {
        if (isInputBlocked) return;

        bool firstCall = float.IsNaN(lastAppliedYaw);
        bool yawChanged = !firstCall && Mathf.Abs(Mathf.DeltaAngle(lastAppliedYaw, cameraYaw)) > RotationChangeThreshold;

        if (!firstCall && !yawChanged) return;

        Quaternion targetRotation = Quaternion.Euler(0f, cameraYaw, 0f);
        playerRigidbody.MoveRotation(targetRotation);
        lastAppliedYaw = cameraYaw;
    }

    public float GetCarriedItemWeight()
    {
        if (playerCarry == null) playerCarry = GetComponent<PlayerCarry>();
        if (playerCarry == null) return 0f;

        if (playerCarry.IsCarrying())
        {
            Carryable carried = playerCarry.GetCarriedObject();
            if (carried != null) return carried.GetWeight();
        }
        else if (playerCarry.IsCoopCarrying())
        {
            Carryable coopCarried = playerCarry.GetCoopCarriedObject();
            if (coopCarried != null && coopCarried.IsCoopCarrying)
                return coopCarried.GetWeight() * 0.5f;
        }

        return 0f;
    }

    public float GetInventoryWeight()
    {
        if (playerInventory == null)
            playerInventory = GetComponent<PlayerInventory>();

        if (playerInventory == null) return 0f;

        return playerInventory.GetTotalInventoryWeight();
    }

    public float GetTotalCarriedWeight()
    {
        return GetCarriedItemWeight() + GetInventoryWeight();
    }

    public float GetCarriedItemWeightModifier()
    {
        float totalWeight = GetTotalCarriedWeight();
        if (totalWeight <= 0f)
            return 1f;

        float normalizedWeight = Mathf.Clamp01(totalWeight / Mathf.Max(maxItemWeight, 0.001f));
        return Mathf.Lerp(1f, minWeightSpeedMultiplier, normalizedWeight);
    }

    public float CurrentWeightModifier => GetCarriedItemWeightModifier();
    public float CurrentCarriedWeight => GetTotalCarriedWeight();

    private void HandleMovement(float cameraYaw)
    {
        currentMoveMode = PlayerMoveMode.Idle;

        if (isInputBlocked)
        {
            if (playerStamina != null)
            {
                playerStamina.SetSprinting(false);
                playerStamina.ResetSprintExhaustion();
            }

            if (playerRigidbody != null)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);

            return;
        }
        if (isHidden)
        {
            if (playerStamina != null)
            {
                playerStamina.SetSprinting(false);
                playerStamina.ResetSprintExhaustion();
            }

            if (playerRigidbody != null)
                playerRigidbody.linearVelocity = new Vector3(0f, playerRigidbody.linearVelocity.y, 0f);

            return;
        }

        Vector2 currentInput = MoveInput;
        Vector3 relativeMovement;

        if (mainCameraTransform != null)
        {
            Quaternion cameraRotation = Quaternion.Euler(0f, cameraYaw, 0f);
            Vector3 cameraForward = cameraRotation * Vector3.forward;
            Vector3 cameraRight = cameraRotation * Vector3.right;

            relativeMovement = cameraRight * currentInput.x + cameraForward * currentInput.y;
        }
        else
            relativeMovement = new Vector3(currentInput.x, 0f, currentInput.y);

        if (relativeMovement.sqrMagnitude > 1f)
            relativeMovement.Normalize();

        float currentSpeed;
        bool isSneak = inputHandler != null && inputHandler.IsSneak;
        bool isSprinting = inputHandler != null && inputHandler.IsSprinting;
        bool hasMovementInput = relativeMovement.sqrMagnitude > 0.001f;

        if (playerStamina != null)
            playerStamina.NotifySprintInput(isSprinting);

        bool canSprint = playerStamina != null && playerStamina.CanSprint;
        bool isActuallySprinting = isSprinting && canSprint && isGrounded && hasMovementInput && !isSneak;

        if (isSneak && isGrounded)
        {
            currentSpeed = sneakSpeed;
            currentMoveMode = PlayerMoveMode.Sneak;
        }
        else if (isActuallySprinting)
        {
            currentSpeed = sprintSpeed;
            currentMoveMode = PlayerMoveMode.Run;
        }
        else
        {
            currentSpeed = walkSpeed;
            currentMoveMode = PlayerMoveMode.Walk;
        }

        if (!hasMovementInput)
            currentMoveMode = PlayerMoveMode.Idle;

        if (playerStamina != null)
        {
            bool isSneakGrounded = isSneak && isGrounded && !isActuallySprinting;
            playerStamina.SetSprinting(isActuallySprinting);
            playerStamina.SetSneaking(isSneakGrounded);

            if (isActuallySprinting)
            {
                playerStamina.ConsumeSprintStamina();
                if (playerStamina.IsExhausted) playerStamina.SetSprinting(false);
            }
        }

        float weightModifier = GetCarriedItemWeightModifier();
        currentSpeed *= weightModifier;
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
                    if (hit.rigidbody == null) shouldBlock = true;
                    
                    else
                    {
                        bool hasDoor = hit.rigidbody.TryGetComponent<DoorController>(out DoorController door);
                        bool hasHinge = hit.rigidbody.TryGetComponent<HingeJoint>(out HingeJoint hinge);
                        bool isDoorLocked = hasDoor && door.IsLocked;

                        if (isDoorLocked) shouldBlock = true;
                        
                        else if (hasHinge || hasDoor)
                        {
                            NetworkObject doorNetObj = hit.rigidbody.GetComponentInParent<NetworkObject>();

                            if (doorNetObj == null)
                                doorNetObj = hit.rigidbody.GetComponent<NetworkObject>();

                            if (doorNetObj != null && pushController != null)
                                pushController.TryPush(doorNetObj, relativeMovement, hit.point, true);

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

            if (Time.time < knockbackEndTime && externalKnockbackVelocity.sqrMagnitude > 0.001f)
            {
                targetVelocity += externalKnockbackVelocity;
                externalKnockbackVelocity = Vector3.Lerp(externalKnockbackVelocity, Vector3.zero, KnockbackDamping * Time.fixedDeltaTime);
            }
            else
                externalKnockbackVelocity = Vector3.zero;

            playerRigidbody.linearVelocity = new Vector3(targetVelocity.x, playerRigidbody.linearVelocity.y, targetVelocity.z);
        }
    }
    private void HandleHideToggle()
    {
        if (isImprisoned.Value) return;

        if (hidePlayer == true)
        {
            if (inputHandler != null && inputHandler.ConsumeHide())
            {
                if (isHidden)
                    SetHideState(false, 0);
                else if (canHide && isGrounded)
                    SetHideState(true, animalHideIndex);
            }
        }
    }
private void SetHideState(bool hide, int animalIndex)
    {
        if (hide == true)
        {
            if (colHide != null)
            {
                colHide.enabled = false;
                if (colHide.TryGetComponent<HideDetect>(out var hideDetect))
                    hideDetect.SetHideSpriteByIndex(animalIndex);
            }
            jumpForce = 0;
        }
        else
        {
            if (colHide != null)
            {
                if (colHide.TryGetComponent<HideDetect>(out var hideDetect))
                    hideDetect.SetHideSpriteByIndex(0);
                
                colHide.enabled = true;
                colHide = null;
            }
            jumpForce = 7f;
        }
 
        isHidden = hide;
        isHidde = hide;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned)
        {
            if (IsOwner)
                SetHideStateServerRpc(hide, animalIndex);
            else if (IsServer)
                SetHideStateClientRpc(hide, animalIndex);
        }
    }

    [ServerRpc]
    private void SetHideStateServerRpc(bool hide, int animalIndex)
    {
        SetHideStateClientRpc(hide, animalIndex);
    }

    [ClientRpc]
    private void SetHideStateClientRpc(bool hide, int animalIndex)
    {
        if (meshPlayer != null) meshPlayer.SetActive(!hide);

        if (colHide != null && colHide.TryGetComponent<HideDetect>(out var hideDetect))
            hideDetect.SetHideSpriteByIndex(hide ? animalIndex : 0);
    }
    private void HandleJump()
    {
        if (inputHandler == null || isInputBlocked || !inputHandler.ConsumeJump()) return;
        if (movementOverride != null && !movementOverride.CanJump) return;
        if (!isGrounded) return;

        lastJumpTime = Time.time;

        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = new Vector3(playerRigidbody.linearVelocity.x, jumpForce, playerRigidbody.linearVelocity.z);
            TriggerAnimation("Jump");
        }

    }

    private void ApplyJumpReleaseCut()
    {
        if (isGrounded || playerRigidbody == null) return;

        if (inputHandler != null && Time.time < lastJumpTime + 0.5f && !inputHandler.IsHoldingJump)
        {
            Vector3 velocity = playerRigidbody.linearVelocity;
            velocity.y += Physics.gravity.y * jumpReleaseVelocityMultiplier * Time.fixedDeltaTime;
            playerRigidbody.linearVelocity = velocity;
        }
    }

    private void ClampUnintendedUpwardVelocity()
    {
        if (playerRigidbody == null || playerRigidbody.isKinematic) return;
        if (Time.time < knockbackEndTime) return;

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
        bool wasGrounded = isGrounded;
        isGrounded = Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out _, castDistance, groundLayerMask, QueryTriggerInteraction.Ignore);

        if (!isGrounded)
        {
            airborneTime += Time.fixedDeltaTime;
            return;
        }

        if (!wasGrounded)
        {
            TriggerAnimation("Landing");
            OnLanded?.Invoke(airborneTime);
        }
        airborneTime = 0f;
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
            cinemachineCam.LookAt = null;
            cinemachineCam.PreviousStateIsValid = false;

            if (cinemachineCam.TryGetComponent<ThirdPersonCameraController>(out var camController))
                camController.BindPlayer(this);
        }

        Camera mainCam = Camera.main;
        if (mainCam != null) mainCameraTransform = mainCam.transform;
    }

    public void ForceLocalControl()
    {
        if (networkController != null) networkController.ForceLocalControl();
    }

    public void ForceReleaseLocalControl()
    {
        if (networkController != null) networkController.ForceReleaseLocalControl();
    }

    public void PrepareForCharacterSwitch()
    {
        isPendingControlTransfer = true;
        pendingTransferTimestamp = Time.unscaledTime;
        SetInputBlocked(true);

        if (animator != null)
        {
            animator.SetFloat(inputXHash, 0f);
            animator.SetFloat(inputYHash, 0f);
        }
    }

    public void ApplyKnockbackServer(Vector3 impulse)
    {
        if (!IsServer || isImprisoned.Value) return;

        if (IsLocallyControlled)
        {
            ApplyKnockbackLocal(impulse);
            return;
        }

        if (IsControlled && ControllingClientId != ulong.MaxValue)
            ApplyKnockbackClientRpc(impulse);
        else if (playerRigidbody != null && !playerRigidbody.isKinematic)
            ApplyKnockbackLocal(impulse);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void ApplyKnockbackClientRpc(Vector3 impulse)
    {
        if (!IsLocallyControlled)
            return;

        ApplyKnockbackLocal(impulse);
    }

    private void ApplyKnockbackLocal(Vector3 impulse)
    {
        if (isImprisoned.Value)
            return;

        externalKnockbackVelocity = new Vector3(impulse.x, 0f, impulse.z);
        knockbackEndTime = Time.time + 0.45f;

        if (playerRigidbody != null && !playerRigidbody.isKinematic)
            playerRigidbody.linearVelocity = new Vector3(impulse.x, Mathf.Max(playerRigidbody.linearVelocity.y, impulse.y), impulse.z);
    }

    public void SetVelocity(Vector3 linearVelocity, Vector3 angularVelocity)
    {
        if (networkController != null)
            networkController.SetVelocity(linearVelocity, angularVelocity);
        else if (playerRigidbody != null)
        {
            if (playerRigidbody.isKinematic)
                playerRigidbody.isKinematic = false;

            playerRigidbody.linearVelocity = linearVelocity;
            playerRigidbody.angularVelocity = angularVelocity;
        }
    }

    #endregion
    #region Player Name & Teleport

    public void SetPlayerNameServer(string name)
    {
        if (nameController != null)
            nameController.SetPlayerNameServer(name);
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (networkController != null)
            networkController.TeleportServer(position, rotation);
    }

    #endregion
    #region Cleanup

    public override void OnNetworkDespawn()
    {
        isImprisoned.OnValueChanged -= HandleImprisonedChanged;
        if (isImprisoned.Value)
            OnAnyImprisonedChanged?.Invoke(this, false);

        if (playerStamina != null)
        {
            playerStamina.SetSprinting(false);
            playerStamina.ResetSprintExhaustion();
        }

        if (animator != null)
        {
            animator.SetFloat(inputXHash, 0f);
            animator.SetFloat(inputYHash, 0f);
        }

        base.OnNetworkDespawn();
    }

    #endregion
    #region Trigger


        private void OnTriggerEnter(Collider other)
    {

        if (other.CompareTag("Hide"))
        {
            canHide = true;
            colHide = other;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Hide"))
        {
            canHide = false;
            isHidde = false; 
            jumpForce = 7f;
        }
    }
        #endregion
}