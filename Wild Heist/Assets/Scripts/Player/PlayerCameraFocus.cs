using Unity.Cinemachine;
using UnityEngine;

/// <summary>Local: trava o look e gira o PanTilt até um alvo (diálogo, painel de senha, etc.).</summary>
public class PlayerCameraFocus : MonoBehaviour
{
    public static PlayerCameraFocus Instance { get; private set; }

    [Header("References")]
    [SerializeField] private CinemachinePanTilt panTilt;
    [SerializeField] private CinemachineInputAxisController lookInput;
    [SerializeField] private CinemachineCamera[] cameras;

    [Header("Focus")]
    [SerializeField, Min(0.1f)] private float focusSpeed = 6f;
    [Tooltip("Height above the target pivot the camera looks at.")]
    [SerializeField] private float focusHeight = 1.5f;

    private Transform focusTarget;
    private bool lookInputWasEnabled;
    private bool isFocusing;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError($"[{nameof(PlayerCameraFocus)}] '{name}': another {nameof(PlayerCameraFocus)} ('{Instance.name}') is already in the scene. Keep only one.");
            enabled = false;
            return;
        }

        Instance = this;

        if (panTilt == null)
            Debug.LogError($"[{nameof(PlayerCameraFocus)}] '{name}' has no {nameof(CinemachinePanTilt)} assigned.");

        if (lookInput == null)
            Debug.LogError($"[{nameof(PlayerCameraFocus)}] '{name}' has no {nameof(CinemachineInputAxisController)} assigned.");

        //foreach (CinemachineCamera c in cameras)
        //{
        //    c.Target.TrackingTarget = 
        //}
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnDisable()
    {
        EndFocus();
    }

    public void BeginFocus(Transform target)
    {
        if (target == null)
        {
            Debug.LogError($"[{nameof(PlayerCameraFocus)}] '{name}': {nameof(BeginFocus)} called with null target.");
            return;
        }

        focusTarget = target;

        if (!isFocusing && lookInput != null)
        {
            lookInputWasEnabled = lookInput.enabled;
            lookInput.enabled = false;
        }

        isFocusing = true;
    }

    public void EndFocus()
    {
        if (!isFocusing)
            return;

        focusTarget = null;
        isFocusing = false;

        if (lookInput != null && lookInputWasEnabled)
            lookInput.enabled = true;
    }

    private void Update()
    {
        if (focusTarget == null || panTilt == null)
            return;

        Vector3 direction = focusTarget.position + Vector3.up * focusHeight - panTilt.transform.position;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        Vector3 euler = Quaternion.LookRotation(direction).eulerAngles;
        float t = 1f - Mathf.Exp(-focusSpeed * Time.deltaTime);

        panTilt.PanAxis.Value = Mathf.LerpAngle(panTilt.PanAxis.Value, Mathf.DeltaAngle(0f, euler.y), t);
        panTilt.TiltAxis.Value = Mathf.LerpAngle(panTilt.TiltAxis.Value, Mathf.DeltaAngle(0f, euler.x), t);
    }
}
