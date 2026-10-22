using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Painel de diálogo do HUD, filho do Canvas da cena (como o AlarmUI). Um por cena.</summary>
[RequireComponent(typeof(CanvasGroup))]
public class DialogueUI : MonoBehaviour
{
    #region References & Settings

    public static DialogueUI Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI speakerText;
    [SerializeField] private TextMeshProUGUI lineText;
    [SerializeField] private Button closeButton;

    [Header("Auto Close")]
    [Tooltip("Fecha se o jogador ou o NPC se afastarem mais que isso (XZ).")]
    [SerializeField, Min(0.5f)] private float maxDistance = 5f;

    private CanvasGroup canvasGroup;
    private NpcDialogue activeSpeaker;
    private PlayerInputActions inputActions;
    private bool isOpen;
    private int openedFrame;
    private int closedFrame = -1;

    public bool IsOpen => isOpen;
    public NpcDialogue ActiveSpeaker => isOpen ? activeSpeaker : null;

    /// <summary>Parâmetro: transform do NPC que está falando.</summary>
    public event System.Action<Transform> Opened;
    public event System.Action Closed;
    public bool CanOpen => !isOpen && Time.frameCount != closedFrame;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}': another {nameof(DialogueUI)} ('{Instance.name}') is already in the scene. Keep only one.");
            enabled = false;
            return;
        }

        Instance = this;
        canvasGroup = GetComponent<CanvasGroup>();

        if (lineText == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs Line Text assigned.");

        if (GetComponentInParent<Canvas>() == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' is not under a Canvas. Place the panel inside the scene HUD Canvas.");

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (isOpen)
            Close();

        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (!isOpen)
            return;

        PlayerController localPlayer = PlayerController.LocalInstance;
        if (activeSpeaker == null || !activeSpeaker.gameObject.activeInHierarchy || localPlayer == null)
        {
            Close();
            return;
        }

        Vector3 delta = activeSpeaker.transform.position - localPlayer.transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > maxDistance * maxDistance)
        {
            Close();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            Close();
    }

    #endregion
    #region Open & Close

    public void Open(NpcDialogue speaker, string speakerName, string line)
    {
        if (speaker == null || !CanOpen)
            return;

        isOpen = true;
        activeSpeaker = speaker;
        openedFrame = Time.frameCount;

        if (speakerText != null)
            speakerText.text = speakerName;

        if (lineText != null)
            lineText.text = line;

        SetVisible(true);

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        if (PlayerCameraFocus.Instance != null)
            PlayerCameraFocus.Instance.BeginFocus(speaker.transform);

        EnableCloseInput();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Opened?.Invoke(speaker.transform);
    }

    public void Close()
    {
        if (!isOpen)
            return;

        NpcDialogue speaker = activeSpeaker;
        isOpen = false;
        activeSpeaker = null;
        closedFrame = Time.frameCount;
        DisableCloseInput();
        SetVisible(false);

        if (PlayerCameraFocus.Instance != null)
            PlayerCameraFocus.Instance.EndFocus();

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (speaker != null)
            speaker.OnLocalDialogueClosed();

        Closed?.Invoke();
    }

    private void SetVisible(bool visible)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    #endregion
    #region Input

    private void EnableCloseInput()
    {
        if (inputActions != null)
            return;

        inputActions = new PlayerInputActions();
        PlayerInputBindings.Register(inputActions);
        inputActions.Player.Interact.performed += HandleInteractPerformed;
        inputActions.Player.Interact.Enable();
    }

    private void DisableCloseInput()
    {
        if (inputActions == null)
            return;

        inputActions.Player.Interact.performed -= HandleInteractPerformed;
        inputActions.Disable();
        inputActions.Dispose();
        inputActions = null;
    }

    private void HandleInteractPerformed(InputAction.CallbackContext context)
    {
        if (Time.frameCount == openedFrame)
            return;

        Close();
    }

    #endregion
}
