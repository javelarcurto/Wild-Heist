using UnityEngine;
using Unity.Cinemachine;

public class PanTiltFocusTarget : MonoBehaviour
{
    #region "References"
    [SerializeField] public CinemachineCamera virtualCamera;
    [SerializeField] public Transform targetObject;
    [SerializeField] public float panSpeed = 10f;

    [SerializeField] public GameObject player;
    public CinemachinePanTilt panTilt;
    public bool isFocusing = false;

    private PlayerController seekerInside;

    [Header("Obstacle Check")]
    [SerializeField] private LayerMask obstacleLayer;
    [SerializeField] private bool isBlockedByWall = false;

    #endregion
    #region "Look"
     void Start()
    {
        if (virtualCamera == null)
        {
            Debug.LogError($"[{nameof(PanTiltFocusTarget)}] '{name}': {nameof(virtualCamera)} is not assigned.");
            return;
        }

        panTilt = virtualCamera.GetComponent<CinemachinePanTilt>();
        if (panTilt == null)
            Debug.LogError($"[{nameof(PanTiltFocusTarget)}] '{name}': '{virtualCamera.name}' has no {nameof(CinemachinePanTilt)}.");

        if (targetObject == null)
            Debug.LogError($"[{nameof(PanTiltFocusTarget)}] '{name}': {nameof(targetObject)} is not assigned.");
    }

     void Update()
    {
        bool isInsideArea = seekerInside != null && seekerInside.IsLocallyControlled;
        
        if (isInsideArea)
        {
            Debug.Log("Player in shine");
            // Faz um Raycast do objeto/câmera até o player para checar se há paredes no meio
            Vector3 origin = transform.position;
            Vector3 targetPos = seekerInside.transform.position;
            Vector3 directionToPlayer = targetPos - origin;
            float distanceToPlayer = directionToPlayer.magnitude;

            if (Physics.Raycast(origin, directionToPlayer.normalized, out RaycastHit hit, distanceToPlayer, obstacleLayer))
            {
                isBlockedByWall = true;
            }
            else
            {
                isBlockedByWall = false;
            }
        }
        else
        {
            isBlockedByWall = false;
        }

        isFocusing = isInsideArea && !isBlockedByWall;
        player = isFocusing ? seekerInside.gameObject : null;

        if (!isFocusing || panTilt == null || targetObject == null)
            return;

        Vector3 direction = targetObject.position - virtualCamera.transform.position;
        Quaternion targetRotation = Quaternion.LookRotation(direction);

        float targetPan = targetRotation.eulerAngles.y;
        float targetTilt = targetRotation.eulerAngles.x;

        panTilt.PanAxis.Value = Mathf.LerpAngle(panTilt.PanAxis.Value, targetPan, Time.deltaTime * panSpeed);
        panTilt.TiltAxis.Value = Mathf.LerpAngle(panTilt.TiltAxis.Value, targetTilt, Time.deltaTime * panSpeed);
    }

    public void Look()
    {
        if (player == null) return;

        Vector3 look = transform.position - player.transform.position;

        if(look != Vector3.zero)
        {
            Quaternion target = Quaternion.LookRotation(look);
            transform.rotation = Quaternion.Lerp(player.transform.rotation, target, Time.deltaTime * 5);
            player.transform.rotation = Quaternion.Lerp(player.transform.rotation, target, Time.deltaTime * 5);
        }
    }

    #endregion
    #region "Trigger"
    public void OnTriggerEnter(Collider other)
    {
        PlayerController seeker = GetShineSeeker(other);
        if (seeker != null)
            seekerInside = seeker;
    }

    public void OnTriggerExit(Collider other)
    {
        PlayerController seeker = GetShineSeeker(other);
        if (seeker != null && seeker == seekerInside)
            seekerInside = null;
    }

    private static PlayerController GetShineSeeker(Collider other)
    {
        PlayerController playerController = other.GetComponentInParent<PlayerController>();
        if (playerController == null)
            return null;

        return PlayerShineSeeker.IsShineSeeker(playerController.gameObject) ? playerController : null;
    }

    #endregion
}