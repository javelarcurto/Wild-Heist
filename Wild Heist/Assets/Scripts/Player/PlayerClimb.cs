using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerClimb : MonoBehaviour, IPlayerMovementOverride
{
    private PlayerController playerController;
    private Rigidbody rb;
    private PlayerInputActions inputActions;

    [Header("Climbing Movement")]
    [SerializeField] private float speedClimb = 4f;
    [SerializeField] private float speedAttach = 12f;
    [SerializeField] private float offsetClimb = 0.45f;

    [Header("Climbing Stability")]
    [SerializeField] private float graceTimer = 0.2f;
    [SerializeField] private float wallNormalSmoothSpeed = 15f;
    [SerializeField] private float playerRotateSpeed = 12f;

    [Header("Climbing Detection")]
    [SerializeField] private LayerMask climbMask = ~0;
    [SerializeField] private Vector3 detectPosition = new Vector3(0f, 1f, 0f);
    [SerializeField] private float detectRadius = 0.35f;
    [SerializeField] private float detectDistance = 1.2f;
    [SerializeField] private float detectMinAngle = 50f;

    private float wallLostTimer;
    private RaycastHit wallRay;
    private Vector3 wallNormal;
    private bool isClimbHeld;
    private PlayerSuspicion suspicion;

    public bool HasWall { get; private set; }
    public bool IsClimbing { get; private set; }
    public Vector3 WallNormal => wallNormal;

    public bool IsOverridingMovement => IsClimbing;
    public bool IsOverridingRotation => IsClimbing;
    public bool CanJump => !IsClimbing;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody>();
        suspicion = GetComponent<PlayerSuspicion>();

        if (suspicion == null)
            Debug.LogError($"[{nameof(PlayerClimb)}] '{name}' has no {nameof(PlayerSuspicion)}. Climbing will not be reported to NPCs.");
    }

    public void EnableInput()
    {
        if (inputActions == null)
        {
            inputActions = new PlayerInputActions();
            PlayerInputBindings.Register(inputActions);
            inputActions.Player.Climb.performed += OnClimbPerformed;
            inputActions.Player.Climb.canceled += OnClimbCanceled;
            inputActions.Enable();
        }
    }

    public void DisableInput()
    {
        if (inputActions != null)
        {
            inputActions.Player.Climb.performed -= OnClimbPerformed;
            inputActions.Player.Climb.canceled -= OnClimbCanceled;
            inputActions.Disable();
            inputActions.Dispose();
            inputActions = null;
        }

        isClimbHeld = false;
        ExitClimb();
    }

    private void OnClimbPerformed(InputAction.CallbackContext context)
    {
        if (playerController != null && (playerController.IsInputBlocked || playerController.IsImprisoned))
            return;

        isClimbHeld = true;
    }

    private void OnClimbCanceled(InputAction.CallbackContext context)
    {
        isClimbHeld = false;
    }

    private void Update()
    {
        if (playerController == null || !playerController.IsLocallyControlled)
            return;

        if (playerController.IsInputBlocked || playerController.IsImprisoned)
        {
            if (IsClimbing)
                ExitClimb();
            return;
        }

        Vector2 moveInput = playerController.MoveInput;
        Tick(moveInput, isClimbHeld);
    }

    public void Tick(Vector2 input, bool climbHeld)
    {
        TrackWall();

        if (!IsClimbing)
        {
            if (climbHeld && HasWall)
            {
                EnterClimb();
            }
            return;
        }

        if (!climbHeld || wallLostTimer > graceTimer)
        {
            ExitClimb();
            return;
        }

        TrackedWallSmoothing();
    }

    private void TrackWall()
    {
        Vector3 origin = transform.position + detectPosition;
        Vector3 castDirection = transform.forward;

        HasWall = Physics.SphereCast(origin, detectRadius, castDirection, out wallRay, detectDistance, climbMask);

        if (HasWall)
        {
            float wallAngle = Vector3.Angle(wallRay.normal, Vector3.up);
            if (wallAngle < detectMinAngle)
            {
                HasWall = false;
                wallLostTimer += Time.deltaTime;
            }
            else
            {
                wallLostTimer = 0f;
            }
        }
        else
        {
            wallLostTimer += Time.deltaTime;
        }
    }

    private void TrackedWallSmoothing()
    {
        if (HasWall)
        {
            wallNormal = Vector3.Slerp(wallNormal, wallRay.normal, wallNormalSmoothSpeed * Time.deltaTime);
        }
    }

    public void EnterClimb()
    {
        if (!HasWall) return;

        IsClimbing = true;
        wallNormal = wallRay.normal;

        if (rb != null)
        {
            rb.useGravity = false;
            rb.linearVelocity = Vector3.zero;
        }

        if (suspicion != null)
            suspicion.ReportClimb(true);
    }

    public void ExitClimb()
    {
        if (!IsClimbing) return;

        IsClimbing = false;
        wallLostTimer = 0f;

        if (rb != null)
        {
            rb.useGravity = true;
        }

        if (suspicion != null)
            suspicion.ReportClimb(false);
    }

    public Vector3 GetMovementVelocity()
    {
        if (!IsClimbing || playerController == null) return Vector3.zero;

        Vector2 moveInput = playerController.MoveInput;

        Vector3 wallUp = Vector3.ProjectOnPlane(Vector3.up, wallNormal).normalized;
        Vector3 wallRight = transform.right;

        Vector3 movement = (wallUp * moveInput.y) + (wallRight * moveInput.x);
        if (movement.sqrMagnitude > 1f)
            movement.Normalize();

        Vector3 moveVelocity = movement * speedClimb;

        Vector3 attachVelocity = Vector3.zero;
        if (HasWall)
        {
            float distanceError = wallRay.distance - offsetClimb;
            attachVelocity = -wallNormal * distanceError * speedAttach;
        }

        return moveVelocity + attachVelocity;
    }

    public Quaternion GetTargetRotation()
    {
        if (wallNormal == Vector3.zero) return transform.rotation;
        return Quaternion.LookRotation(-wallNormal, Vector3.up);
    }

    public float GetRotationSpeed() => playerRotateSpeed;

    public void OnLocalControlLost()
    {
        DisableInput();
    }

    private void OnDisable()
    {
        DisableInput();
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position + detectPosition;
        Vector3 castDirection = transform.forward;

        Gizmos.color = HasWall ? Color.green : Color.red;
        Gizmos.DrawLine(origin, origin + castDirection * detectDistance);
        Gizmos.DrawWireSphere(origin + castDirection * detectDistance, detectRadius);

        if (HasWall)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(wallRay.point, 0.1f);
        }
    }
}
