using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;

public class SceneLoaderManager : MonoBehaviour
{
    public static SceneLoaderManager Instance { get; private set; }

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

    public void LoadNetworkScene(string sceneName)
    {
        if (NetworkManager.Singleton == null || string.IsNullOrEmpty(sceneName))
            return;

        NetworkManager.Singleton.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    public void LoadNetworkScene(SceneData targetScene)
    {
        if (targetScene == null || string.IsNullOrEmpty(targetScene.SceneName))
            return;

        LoadNetworkScene(targetScene.SceneName);
    }

    public void LoadScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
            return;

        SceneManager.LoadScene(sceneName);
    }

    public void LoadScene(SceneData targetScene)
    {
        if (targetScene == null || string.IsNullOrEmpty(targetScene.SceneName))
            return;

        LoadScene(targetScene.SceneName);
    }
}
