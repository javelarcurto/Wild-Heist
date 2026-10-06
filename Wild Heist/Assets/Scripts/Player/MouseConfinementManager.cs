using UnityEngine;

public class MouseConfinementManager : MonoBehaviour
{
    #region Singleton & State

    public static MouseConfinementManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
    
    private static int gameplayRefCount = 0;
    private static int inputBlockRefCount = 0;
    private static bool isApplicationFocused = true;

    #endregion
    #region Public API

    public static void SetGameplayActive(bool active)
    {
        if (active)
            gameplayRefCount = Mathf.Max(0, gameplayRefCount) + 1;
        else
            gameplayRefCount = Mathf.Max(0, gameplayRefCount - 1);

        Refresh();
    }

    public static void SetInputBlocked(bool blocked)
    {
        if (blocked)
            inputBlockRefCount = Mathf.Max(0, inputBlockRefCount) + 1;
        else
            inputBlockRefCount = Mathf.Max(0, inputBlockRefCount - 1);

        Refresh();
    }

    #endregion
    #region Internal Logic

    private void OnApplicationFocus(bool hasFocus)
    {
        isApplicationFocused = hasFocus;
        Refresh();
    }

    private static void Refresh()
    {
        bool shouldConfine = isApplicationFocused && gameplayRefCount > 0 && inputBlockRefCount == 0;
        if (shouldConfine)
        {
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible   = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
            Instance = null;
        }
    }

    #endregion
}