using UnityEngine;
using UnityEngine.Localization;

public enum SceneType
{
    Lobby,
    Gameplay
}

[CreateAssetMenu(fileName = "New Scene Data", menuName = "Scriptables/Scene Data")]
public class SceneData : ScriptableObject
{
    [Header("Scene")]
    [SerializeField] private int sceneId;
    [SerializeField] private string sceneName;
    [SerializeField] private SceneType sceneType;

    [Header("Flow")]
    [SerializeField] private SceneData nextScene;
    [SerializeField] private SceneData returnScene;

    public int SceneId => sceneId;
    public string SceneName => sceneName;
    public SceneType SceneType => sceneType;
    public SceneData NextScene => nextScene;
    public SceneData ReturnScene => returnScene;
}