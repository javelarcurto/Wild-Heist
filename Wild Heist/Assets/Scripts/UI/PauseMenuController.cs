using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using WildHeist.UI;

public sealed class PauseMenuController : MonoBehaviour
{
    #region References & State

    [Header("Panels")]
    [SerializeField] private GameObject pauseMenuPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject leaveConfirmPanel;

    [Header("Juice")]
    [SerializeField] private CanvasGroup pauseCanvasGroup;
    [SerializeField] private RectTransform menuContent;
    [SerializeField, Min(0.01f)] private float openDuration = 0.2f;
    [SerializeField] private float slideDistance = 60f;

    [Header("Camera Control")]
    [SerializeField] private CinemachineInputAxisController lookInput;

    private bool isPaused;
    private bool lookInputWasEnabled;
    private float menuContentBaseX;

    public static bool IsPaused { get; private set; }

    #endregion
    #region Lifecycle

    private void Awake()
    {
        if (menuContent != null)
            menuContentBaseX = menuContent.anchoredPosition.x;

        EnsureMenuClosed();
    }

    private void OnDestroy()
    {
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

        // Nas configuracoes e na confirmacao o B / Esc volta pro pause pelo MenuPanelNavigation
        if (IsOpen(settingsPanel) || IsOpen(leaveConfirmPanel)) return;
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

        ShowPauseMenu();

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

        HidePanels();

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        EnableCameraLook();
    }

    public void ShowPauseMenu()
    {
        SetActive(settingsPanel, false);
        SetActive(leaveConfirmPanel, false);
        SetActive(pauseMenuPanel, true);
        PlayOpenAnimation();
    }

    public void ShowSettings()
    {
        SetActive(pauseMenuPanel, false);
        SetActive(settingsPanel, true);
    }

    public void ShowLeaveConfirm()
    {
        SetActive(pauseMenuPanel, false);
        SetActive(leaveConfirmPanel, true);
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

        HidePanels();

        EnableCameraLook();

        if (MultiplayerUIController.Instance != null)
            MultiplayerUIController.Instance.LeaveSessionToMainMenu();
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer))
                MainMenuUIController.ShowConnectionLostPopupOnLoad = true;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                NetworkManager.Singleton.Shutdown();
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }

    #endregion
    #region Helpers

    private void PlayOpenAnimation()
    {
        if (pauseCanvasGroup != null)
        {
            LeanTween.cancel(pauseCanvasGroup.gameObject);
            pauseCanvasGroup.alpha = 0f;
            LeanTween.alphaCanvas(pauseCanvasGroup, 1f, openDuration)
                .setEase(LeanTweenType.easeOutQuad)
                .setIgnoreTimeScale(true);
        }

        if (menuContent != null)
        {
            LeanTween.cancel(menuContent.gameObject);
            menuContent.anchoredPosition = new Vector2(menuContentBaseX - slideDistance, menuContent.anchoredPosition.y);
            LeanTween.moveX(menuContent, menuContentBaseX, openDuration * 1.5f)
                .setEase(LeanTweenType.easeOutBack)
                .setIgnoreTimeScale(true);
        }
    }

    private void HidePanels()
    {
        if (pauseCanvasGroup != null)
            LeanTween.cancel(pauseCanvasGroup.gameObject);

        if (menuContent != null)
        {
            LeanTween.cancel(menuContent.gameObject);
            menuContent.anchoredPosition = new Vector2(menuContentBaseX, menuContent.anchoredPosition.y);
        }

        SetActive(pauseMenuPanel, false);
        SetActive(settingsPanel, false);
        SetActive(leaveConfirmPanel, false);
    }

    private void EnsureMenuClosed()
    {
        isPaused = false;
        IsPaused = false;

        HidePanels();
    }

    private void RestorePlayerState()
    {
        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(false);

        EnableCameraLook();
    }

    private static bool IsOpen(GameObject panel)
    {
        return panel != null && panel.activeInHierarchy;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null)
            target.SetActive(active);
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
