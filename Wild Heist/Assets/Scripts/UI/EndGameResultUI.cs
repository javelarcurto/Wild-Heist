using System.Collections;
using UnityEngine;

public class EndGameResultUI : MonoBehaviour
{
    public static EndGameResultUI Instance { get; private set; }

    #region References & Lifecycle 

    [Header("Panels")]
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private GameObject failurePanel;
    [SerializeField] private GameObject backgroundOverlay;

    private bool hasShownResult = false;
    private bool hasRequestedLobbyReturn = false;
    private Coroutine autoReturnCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        FindPanelsIfNeeded();

        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        if (failurePanel != null)
            failurePanel.SetActive(false);

        if (backgroundOverlay != null)
            backgroundOverlay.SetActive(false);

        HookReturnButtons();
    }

    private void OnEnable()
    {
        SubscribeToManager();
    }

    private void Start()
    {
        SubscribeToManager();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        UnsubscribeFromManager();
    }

    #endregion
    #region Panel Setup

    private void FindPanelsIfNeeded()
    {
        if (victoryPanel == null)
        {
            Transform t = transform.Find("VictoryPanel") ?? transform.Find("Victory Panel");
            if (t != null)
                victoryPanel = t.gameObject;
        }

        if (failurePanel == null)
        {
            Transform t = transform.Find("FailurePanel") ?? transform.Find("Failure Panel");
            if (t != null)
                failurePanel = t.gameObject;
        }

        if (backgroundOverlay == null)
        {
            Transform t = transform.Find("BackgroundOverlay") ?? transform.Find("Background Overlay");
            if (t != null)
                backgroundOverlay = t.gameObject;
        }
    }

    #endregion
    #region Manager Subscription

    private void SubscribeToManager()
    {
        if (PhaseObjectiveManager.Instance != null)
        {
            PhaseObjectiveManager.Instance.OnEndGameResult -= HandleEndGameResult;
            PhaseObjectiveManager.Instance.OnEndGameResult += HandleEndGameResult;

            if (PhaseObjectiveManager.Instance.CurrentResult.HasValue)
                HandleEndGameResult(PhaseObjectiveManager.Instance.CurrentResult.Value);
        }
    }

    private void UnsubscribeFromManager()
    {
        if (PhaseObjectiveManager.Instance != null)
            PhaseObjectiveManager.Instance.OnEndGameResult -= HandleEndGameResult;
    }

    #endregion
    #region End Game Result

    public void HandleEndGameResult(EndGameResultData data)
    {
        if (hasShownResult)
            return;

        hasShownResult = true;

        FindPanelsIfNeeded();
        HookReturnButtons();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (PlayerController.LocalInstance != null)
            PlayerController.LocalInstance.SetInputBlocked(true);

        gameObject.SetActive(true);

        if (backgroundOverlay != null)
            backgroundOverlay.SetActive(true);

        if (data.isVictory)
        {
            if (failurePanel != null)
                failurePanel.SetActive(false);

            if (victoryPanel != null)
                victoryPanel.SetActive(true);
        }
        else
        {
            if (victoryPanel != null)
                victoryPanel.SetActive(false);

            if (failurePanel != null)
                failurePanel.SetActive(true);
        }

        if (autoReturnCoroutine != null)
            StopCoroutine(autoReturnCoroutine);

        autoReturnCoroutine = StartCoroutine(AutoReturnToLobbyRoutine(10f));
    }

    #endregion
    #region Lobby Return

    private IEnumerator AutoReturnToLobbyRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        ReturnToLobby();
    }

    public void ReturnToLobby()
    {
        if (hasRequestedLobbyReturn)
            return;

        hasRequestedLobbyReturn = true;

        if (autoReturnCoroutine != null)
        {
            StopCoroutine(autoReturnCoroutine);
            autoReturnCoroutine = null;
        }

        if (PhaseObjectiveManager.Instance != null)
            PhaseObjectiveManager.Instance.RequestImmediateReturnToLobbyRpc();
    }

    #endregion
}