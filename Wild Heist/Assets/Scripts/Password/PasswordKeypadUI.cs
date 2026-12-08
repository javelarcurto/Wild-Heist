using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

public class PasswordKeypadUI : MonoBehaviour
{
    #region References & Settings

    [Header("UI")]
    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI displayText;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Buttons")]
    [Tooltip("Index = digit (0-9).")]
    [SerializeField] private Button[] digitButtons = new Button[10];
    [SerializeField] private Button deleteButton;
    [SerializeField] private Button submitButton;
    [SerializeField] private Button closeButton;

    [Header("Feedback")]
    [SerializeField] private string wrongPasswordMessage = "Wrong password";
    [SerializeField] private char emptySlotChar = '_';

    private readonly StringBuilder input = new StringBuilder(DigitalPanel.MaxPasswordLength);
    private DigitalPanel activePanel;
    private bool awaitingResult;
    private bool loggedMissingCameraFocus;
    private bool showingWrongPasswordFeedback;

    public bool IsOpen => activePanel != null;

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (root == null || displayText == null)
            Debug.LogError($"[{nameof(PasswordKeypadUI)}] '{name}' needs Root and Display Text assigned.");

        if (digitButtons == null || digitButtons.Length != 10)
            Debug.LogError($"[{nameof(PasswordKeypadUI)}] '{name}' needs exactly 10 digit buttons (index = digit).");

        BindButtons();

        if (root != null)
            root.SetActive(false);

        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;

        if (IsOpen)
            Close();
    }

    private void BindButtons()
    {
        if (digitButtons != null)
        {
            for (int i = 0; i < digitButtons.Length; i++)
            {
                if (digitButtons[i] == null)
                    continue;

                int digit = i;
                digitButtons[i].onClick.AddListener(() => AppendDigit(digit));
            }
        }

        if (deleteButton != null)
            deleteButton.onClick.AddListener(DeleteDigit);

        if (submitButton != null)
            submitButton.onClick.AddListener(Submit);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        if (!activePanel.IsLocked)
        {
            Close();
            return;
        }

        HandleKeyboard();
    }

    #endregion
    #region Open & Close

    public void Open(DigitalPanel panel)
    {
        if (panel == null || IsOpen)
            return;

        if (!gameObject.scene.IsValid())
        {
            Debug.LogError($"[{nameof(PasswordKeypadUI)}] '{name}' is a prefab asset, not a scene instance. Place it in the scene or let {nameof(PasswordKeypad)} instantiate it.");
            return;
        }

        activePanel = panel;
        activePanel.OnLocalPasswordResult += HandlePasswordResult;
        awaitingResult = false;
        input.Clear();
        showingWrongPasswordFeedback = false;
        SetFeedback(string.Empty);
        RefreshDisplay();

        if (root != null)
            root.SetActive(true);

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        BeginCameraFocus(panel.transform);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        activePanel.OnLocalPasswordResult -= HandlePasswordResult;
        activePanel = null;
        awaitingResult = false;
        input.Clear();
        showingWrongPasswordFeedback = false;

        if (root != null)
            root.SetActive(false);

        if (PlayerCameraFocus.Instance != null)
            PlayerCameraFocus.Instance.EndFocus();

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void BeginCameraFocus(Transform target)
    {
        if (PlayerCameraFocus.Instance != null)
        {
            PlayerCameraFocus.Instance.BeginFocus(target);
            return;
        }

        if (loggedMissingCameraFocus)
            return;

        loggedMissingCameraFocus = true;
        Debug.LogError($"[{nameof(PasswordKeypadUI)}] '{name}': no {nameof(PlayerCameraFocus)} in the scene. Add it to PlayerCamera.");
    }

    #endregion
    #region Input

    private void HandleKeyboard()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (keyboard.backspaceKey.wasPressedThisFrame)
            DeleteDigit();

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            Submit();

        for (int digit = 0; digit <= 9; digit++)
        {
            Key rowKey = digit == 0 ? Key.Digit0 : Key.Digit1 + (digit - 1);
            if (keyboard[rowKey].wasPressedThisFrame || keyboard[Key.Numpad0 + digit].wasPressedThisFrame)
                AppendDigit(digit);
        }
    }

    private void AppendDigit(int digit)
    {
        if (!IsOpen || awaitingResult || input.Length >= activePanel.PasswordLength)
            return;

        input.Append((char)('0' + digit));
        showingWrongPasswordFeedback = false;
        SetFeedback(string.Empty);
        RefreshDisplay();
    }

    private void DeleteDigit()
    {
        if (!IsOpen || awaitingResult || input.Length == 0)
            return;

        input.Length--;
        RefreshDisplay();
    }

    private void Submit()
    {
        if (!IsOpen || awaitingResult || input.Length != activePanel.PasswordLength)
            return;

        awaitingResult = true;
        activePanel.SubmitPassword(input.ToString());
    }

    private void HandlePasswordResult(bool success)
    {
        awaitingResult = false;

        if (success)
        {
            Close();
            return;
        }

        input.Clear();
        showingWrongPasswordFeedback = true;
        SetFeedback(LocalizationHelper.GetUI("KEYPAD_WRONG_PASSWORD", wrongPasswordMessage));
        RefreshDisplay();
    }

    private void HandleLocaleChanged(Locale _)
    {
        if (IsOpen && showingWrongPasswordFeedback)
            SetFeedback(LocalizationHelper.GetUI("KEYPAD_WRONG_PASSWORD", wrongPasswordMessage));
    }

    #endregion
    #region Display

    private void RefreshDisplay()
    {
        if (displayText == null || activePanel == null)
            return;

        int length = activePanel.PasswordLength;
        StringBuilder builder = new StringBuilder(length * 2);
        for (int i = 0; i < length; i++)
        {
            if (i > 0)
                builder.Append(' ');

            builder.Append(i < input.Length ? input[i] : emptySlotChar);
        }

        displayText.text = builder.ToString();
    }

    private void SetFeedback(string message)
    {
        if (feedbackText != null)
            feedbackText.text = message;
    }

    #endregion
}
