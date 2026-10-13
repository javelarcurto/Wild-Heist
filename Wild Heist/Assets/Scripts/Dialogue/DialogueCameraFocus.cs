using Unity.Cinemachine;
using UnityEngine;

/// <summary>Local: enquanto o diálogo está aberto, desliga o look do jogador e gira o PanTilt até o NPC.</summary>
public class DialogueCameraFocus : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CinemachinePanTilt panTilt;
    [SerializeField] private CinemachineInputAxisController lookInput;
    [SerializeField] private DialogueUI dialogueUI;

    [Header("Focus")]
    [SerializeField, Min(0.1f)] private float focusSpeed = 6f;
    [Tooltip("Altura acima do pivô do NPC para onde a câmera olha.")]
    [SerializeField] private float focusHeight = 1.5f;

    private Transform focusTarget;
    private bool lookInputWasEnabled;

    private void Awake()
    {
        if (panTilt == null)
            Debug.LogError($"[{nameof(DialogueCameraFocus)}] '{name}' has no {nameof(CinemachinePanTilt)} assigned.");

        if (lookInput == null)
            Debug.LogError($"[{nameof(DialogueCameraFocus)}] '{name}' has no {nameof(CinemachineInputAxisController)} assigned.");

        if (dialogueUI == null)
            Debug.LogError($"[{nameof(DialogueCameraFocus)}] '{name}' has no {nameof(DialogueUI)} assigned.");
    }

    private void OnEnable()
    {
        if (dialogueUI == null)
            return;

        dialogueUI.Opened += HandleOpened;
        dialogueUI.Closed += HandleClosed;
    }

    private void OnDisable()
    {
        if (dialogueUI != null)
        {
            dialogueUI.Opened -= HandleOpened;
            dialogueUI.Closed -= HandleClosed;
        }

        HandleClosed();
    }

    private void HandleOpened(Transform speaker)
    {
        focusTarget = speaker;

        if (lookInput != null)
        {
            lookInputWasEnabled = lookInput.enabled;
            lookInput.enabled = false;
        }
    }

    private void HandleClosed()
    {
        if (focusTarget == null)
            return;

        focusTarget = null;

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
