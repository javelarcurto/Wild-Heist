using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class PauseMenuController : MonoBehaviour
{
    #region References & State

    [Header("UI References")]
    [SerializeField] private GameObject pauseMenuPanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button quitButton;

    [Header("Camera Control")]
    [SerializeField] private CinemachineInputAxisController lookInput;

    private bool isPaused;
    private bool buttonsInitialized;
    private bool lookInputWasEnabled;

    public static bool IsPaused { get; private set; }

    #endregion
    #region Lifecycle

    private void Awake()
    {
        BindButtons();
        EnsureMenuClosed();
    }

    private void OnDestroy()
    {
        UnbindButtons();

        if (IsPaused)
        {
            IsPaused = false;
            RestorePlayerState();
        }
    }

    private void Update()
    {
        bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool gamepadStartPressed = Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;

        if (!escapePressed && !gamepadStartPressed) return;
        if (!isPaused && IsAnotherUIOpen()) return;

        if (isPaused)
            Resume();
        else
            Pause();
    }

    #endregion
    #region Pause & Resume

    private void Pause()
    {
        if (isPaused)
            return;

        isPaused = true;
        IsPaused = true;

        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(true);

        BindButtons();

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        DisableCameraLook();
    }

    public void Resume()
    {
        if (!isPaused)
            return;

        isPaused = false;
        IsPaused = false;

        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        EnableCameraLook();
    }

    #endregion
    #region Camera Look Control

    private void DisableCameraLook()
    {
        if (lookInput == null)
            lookInput = Object.FindFirstObjectByType<CinemachineInputAxisController>();

        if (lookInput != null)
        {
            lookInputWasEnabled = lookInput.enabled;
            lookInput.enabled = false;
        }
    }

    private void EnableCameraLook()
    {
        if (lookInput == null)
            lookInput = Object.FindFirstObjectByType<CinemachineInputAxisController>();

        if (lookInput != null && lookInputWasEnabled)
        {
            lookInput.enabled = true;
        }
    }

    #endregion
    #region Quit to Main Menu

    public void QuitToMainMenu()
    {
        isPaused = false;
        IsPaused = false;

        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);

        EnableCameraLook();

        if (MultiplayerUIController.Instance != null)
            MultiplayerUIController.Instance.LeaveSessionToMainMenu();
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }

    #endregion
    #region Helpers

    private void BindButtons()
    {
        if (buttonsInitialized)
            return;

        if (resumeButton != null)
        {
            resumeButton.onClick.RemoveListener(Resume);
            resumeButton.onClick.AddListener(Resume);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(QuitToMainMenu);
            quitButton.onClick.AddListener(QuitToMainMenu);
        }

        if (resumeButton != null && quitButton != null)
            buttonsInitialized = true;
    }

    private void UnbindButtons()
    {
        if (resumeButton != null)
            resumeButton.onClick.RemoveListener(Resume);

        if (quitButton != null)
            quitButton.onClick.RemoveListener(QuitToMainMenu);

        buttonsInitialized = false;
    }

    private void EnsureMenuClosed()
    {
        isPaused = false;
        IsPaused = false;

        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);
    }

    private void RestorePlayerState()
    {
        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        EnableCameraLook();
    }

    private static bool IsAnotherUIOpen()
    {
        if (CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen)
            return true;

        if (DialogueUI.Instance != null && DialogueUI.Instance.IsOpen)
            return true;

        PasswordKeypadUI keypad = Object.FindFirstObjectByType<PasswordKeypadUI>();
        if (keypad != null && keypad.IsOpen)
            return true;

        return false;
    }

    #endregion
}