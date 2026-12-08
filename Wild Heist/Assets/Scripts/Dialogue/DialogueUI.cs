using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

/// <summary>Reply dialogue HUD panel. One per scene, child of the HUD Canvas.</summary>
[RequireComponent(typeof(CanvasGroup))]
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }

    [Header("Text")]
    [SerializeField] private TextMeshProUGUI speakerText;
    [SerializeField] private TextMeshProUGUI lineText;

    [Header("Attention")]
    [SerializeField] private Image normalFill;
    [SerializeField] private Image reverseFill;

    [Header("Patience")]
    [SerializeField] private Image[] patiencePips = new Image[3];
    [SerializeField] private Color patienceLitColor = new Color(0.85f, 0.2f, 0.15f, 1f);
    [SerializeField] private Color patienceDimColor = new Color(1f, 1f, 1f, 0.2f);

    [Header("Choices")]
    [SerializeField] private Button option1Button;
    [SerializeField] private Button option2Button;
    [SerializeField] private Button option3Button;
    [SerializeField] private Button option4Button;
    [SerializeField] private TextMeshProUGUI option1Label;
    [SerializeField] private TextMeshProUGUI option2Label;
    [SerializeField] private TextMeshProUGUI option3Label;
    [SerializeField] private TextMeshProUGUI option4Label;
    [SerializeField] private Color lockedOptionColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color unlockedOptionColor = Color.white;

    [Header("Auto Close")]
    [SerializeField, Min(0.5f)] private float maxDistance = 5f;

    private CanvasGroup canvasGroup;
    private NpcDialogue activeSpeaker;
    private PlayerInputActions inputActions;
    private bool isOpen;
    private bool choicesVisible;
    private bool choicesEnabled;
    private bool allowSilence;
    private byte enabledMask;
    private int openedFrame;
    private int closedFrame = -1;
    private string currentSpeakerKey = string.Empty;
    private string currentLineKey = string.Empty;
    private readonly string[] currentOptionKeys = new string[4];

    public bool IsOpen => isOpen;
    public NpcDialogue ActiveSpeaker => isOpen ? activeSpeaker : null;
    public event System.Action<Transform> Opened;
    public event System.Action Closed;
    public bool CanOpen => !isOpen && Time.frameCount != closedFrame;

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
        ValidateReferences();
        WireButtons();
        SetVisible(false);
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;

        if (isOpen)
            CloseFromSpeaker();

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
            RequestSilence();
    }

    /// <summary>Compatibilidade com chamadas legado do sistema de diálogo sequencial.</summary>
    public void Open(NpcDialogue speaker, string speakerName, string line)
    {
        OpenWaiting(speaker);
        currentSpeakerKey = speakerName ?? string.Empty;
        currentLineKey = line ?? string.Empty;
        RefreshLocalizedTexts();
    }

    public void OpenWaiting(NpcDialogue speaker)
    {
        if (speaker == null || !CanOpen)
            return;

        isOpen = true;
        activeSpeaker = speaker;
        openedFrame = Time.frameCount;
        choicesEnabled = false;
        choicesVisible = true;
        allowSilence = true;
        enabledMask = 0;

        currentSpeakerKey = string.Empty;
        currentLineKey = string.Empty;
        currentOptionKeys[0] = "...";
        currentOptionKeys[1] = "...";
        currentOptionKeys[2] = "...";
        currentOptionKeys[3] = "DLG_SILENCE";

        RefreshLocalizedTexts();
        SetChoicesVisible(true);
        ApplyEnabledMask(0);
        RefreshPatience(0);
        RefreshAttention(1f);
        BringToFront();
        SetVisible(true);
        BlockPlayer(true);
        EnableCloseInput();
        Opened?.Invoke(speaker.transform);
    }

    public void ShowChoices(
        NpcDialogue speaker,
        string speakerName,
        string guardLine,
        string[] labels,
        byte mask,
        byte patienceValue,
        float attentionNorm,
        bool silenceAllowed)
    {
        if (speaker == null)
            return;

        if (!isOpen)
            OpenWaiting(speaker);

        activeSpeaker = speaker;
        allowSilence = silenceAllowed;
        enabledMask = mask;
        choicesEnabled = true;

        currentSpeakerKey = speakerName ?? string.Empty;
        currentLineKey = guardLine ?? string.Empty;
        currentOptionKeys[0] = labels != null && labels.Length > 0 ? labels[0] : "...";
        currentOptionKeys[1] = labels != null && labels.Length > 1 ? labels[1] : "...";
        currentOptionKeys[2] = labels != null && labels.Length > 2 ? labels[2] : "...";
        currentOptionKeys[3] = labels != null && labels.Length > 3 ? labels[3] : "...";

        RefreshLocalizedTexts();
        SetChoicesVisible(true);
        ApplyEnabledMask(mask);
        RefreshPatience(patienceValue);
        RefreshAttention(attentionNorm);
    }

    public void ShowReply(string guardLine)
    {
        if (!isOpen)
            return;

        currentLineKey = guardLine ?? string.Empty;
        if (lineText != null)
            lineText.text = LocalizationHelper.GetDialogue(currentLineKey);

        choicesEnabled = false;
        HideChoices();
    }

    public void HideChoices()
    {
        choicesEnabled = false;
        SetChoicesVisible(false);
    }

    public void RefreshPatience(int value)
    {
        if (patiencePips == null)
            return;

        for (int i = 0; i < patiencePips.Length; i++)
        {
            if (patiencePips[i] == null)
                continue;

            patiencePips[i].color = i < value ? patienceLitColor : patienceDimColor;
        }
    }

    public void RefreshAttention(float normalized)
    {
        float amount = Mathf.Clamp01(normalized);

        if (normalFill != null)
            normalFill.fillAmount = amount;

        if (reverseFill != null)
            reverseFill.fillAmount = amount;
    }

    public void CloseFromSpeaker()
    {
        if (!isOpen)
            return;

        FinishClose(notifySpeaker: false);
    }

    public void Close()
    {
        if (!isOpen)
            return;

        FinishClose(notifySpeaker: true);
    }

    private void RequestSilence()
    {
        if (!isOpen || activeSpeaker == null || Time.frameCount == openedFrame)
            return;

        if (!choicesEnabled || !choicesVisible || !allowSilence)
            return;

        activeSpeaker.OnLocalChoseSilence();
    }

    private void FinishClose(bool notifySpeaker)
    {
        NpcDialogue speaker = activeSpeaker;
        isOpen = false;
        activeSpeaker = null;
        closedFrame = Time.frameCount;
        choicesEnabled = false;
        choicesVisible = false;
        allowSilence = true;
        DisableCloseInput();
        SetVisible(false);
        BlockPlayer(false);

        if (notifySpeaker && speaker != null)
            speaker.OnLocalDialogueClosed();

        Closed?.Invoke();
    }

    private void BlockPlayer(bool blocked)
    {
        if (PlayerCameraFocus.Instance != null)
        {
            if (blocked && activeSpeaker != null)
                PlayerCameraFocus.Instance.BeginFocus(activeSpeaker.transform);
            else if (!blocked)
                PlayerCameraFocus.Instance.EndFocus();
        }

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(blocked);

        Cursor.lockState = blocked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = blocked;
    }

    private void SetVisible(bool visible)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    private void BringToFront()
    {
        transform.SetAsLastSibling();
    }

    private void ValidateReferences()
    {
        if (lineText == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs Line Text assigned.");
        if (normalFill == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs Normal Fill assigned.");
        if (reverseFill == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs Reverse Fill assigned.");
        if (patiencePips == null || patiencePips.Length < 3)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs 3 patience pips assigned. Remove Pip4 from the prefab.");
        if (option1Button == null || option2Button == null || option3Button == null || option4Button == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs all 4 option buttons assigned.");
        if (option1Label == null || option2Label == null || option3Label == null || option4Label == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' needs all 4 option labels assigned.");
        if (GetComponentInParent<Canvas>() == null)
            Debug.LogError($"[{nameof(DialogueUI)}] '{name}' is not under a Canvas. Place the panel inside the scene HUD Canvas.");
    }

    private void WireButtons()
    {
        if (option1Button != null)
            option1Button.onClick.AddListener(() => Choose(0));
        if (option2Button != null)
            option2Button.onClick.AddListener(() => Choose(1));
        if (option3Button != null)
            option3Button.onClick.AddListener(() => Choose(2));
        if (option4Button != null)
            option4Button.onClick.AddListener(() => Choose(3));
    }

    private void Choose(int index)
    {
        if (!isOpen || activeSpeaker == null || !choicesEnabled || !choicesVisible)
            return;

        if ((enabledMask & (1 << index)) == 0)
            return;

        activeSpeaker.OnLocalChoseOption(index);
    }

    private void OnSelectedLocaleChanged(Locale _)
    {
        RefreshLocalizedTexts();
    }

    private void RefreshLocalizedTexts()
    {
        if (!isOpen)
            return;

        if (speakerText != null)
            speakerText.text = LocalizationHelper.GetDialogue(currentSpeakerKey);
        if (lineText != null)
            lineText.text = LocalizationHelper.GetDialogue(currentLineKey);

        SetOptionLabels(
            LocalizationHelper.GetDialogue(currentOptionKeys[0]),
            LocalizationHelper.GetDialogue(currentOptionKeys[1]),
            LocalizationHelper.GetDialogue(currentOptionKeys[2]),
            LocalizationHelper.GetDialogue(currentOptionKeys[3]));
    }

    private void SetOptionLabels(string one, string two, string three, string four)
    {
        if (option1Label != null)
            option1Label.text = one;
        if (option2Label != null)
            option2Label.text = two;
        if (option3Label != null)
            option3Label.text = three;
        if (option4Label != null)
            option4Label.text = four;
    }

    private void SetChoicesVisible(bool visible)
    {
        choicesVisible = visible;
        SetButtonActive(option1Button, visible);
        SetButtonActive(option2Button, visible);
        SetButtonActive(option3Button, visible);
        SetButtonActive(option4Button, visible);
    }

    private static void SetButtonActive(Button button, bool active)
    {
        if (button != null)
            button.gameObject.SetActive(active);
    }

    private void ApplyEnabledMask(byte mask)
    {
        SetOptionState(0, option1Button, option1Label, mask);
        SetOptionState(1, option2Button, option2Label, mask);
        SetOptionState(2, option3Button, option3Label, mask);
        SetOptionState(3, option4Button, option4Label, mask);
    }

    private void SetOptionState(int index, Button button, TextMeshProUGUI label, byte mask)
    {
        bool enabled = (mask & (1 << index)) != 0;
        if (button != null)
            button.interactable = enabled && choicesEnabled;

        if (label != null)
            label.color = enabled ? unlockedOptionColor : lockedOptionColor;
    }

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

        RequestSilence();
    }
}
