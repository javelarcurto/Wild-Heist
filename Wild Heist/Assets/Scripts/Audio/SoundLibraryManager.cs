using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundLibraryManager : MonoBehaviour
{
    [Serializable]
    public class SceneLibraryEntry
    {
        public string sceneName;
        public SoundLibrary library;
    }

    public static SoundLibraryManager Instance { get; private set; }

    [Header("Global Fallback Library")]
    [SerializeField] private SoundLibrary globalLibrary;

    [Header("Scene Libraries")]
    [SerializeField] private List<SceneLibraryEntry> sceneLibraries = new List<SceneLibraryEntry>();

    private readonly Dictionary<string, SoundLibrary> sceneLibraryMap = new Dictionary<string, SoundLibrary>(StringComparer.OrdinalIgnoreCase);

    public SoundLibrary CurrentLibrary { get; private set; }
    public SoundLibrary GlobalLibrary => globalLibrary;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        BuildSceneLibraryMap();
        if (globalLibrary != null)
            globalLibrary.Init(false);

        SceneManager.sceneLoaded += OnSceneLoaded;
        SetLibraryByScene(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetLibraryByScene(scene.name);
    }

    private void BuildSceneLibraryMap()
    {
        sceneLibraryMap.Clear();
        if (sceneLibraries == null)
            return;

        for (int i = 0; i < sceneLibraries.Count; i++)
        {
            SceneLibraryEntry entry = sceneLibraries[i];
            if (entry == null || string.IsNullOrEmpty(entry.sceneName) || entry.library == null)
                continue;

            string key = entry.sceneName.Trim();
            if (!sceneLibraryMap.ContainsKey(key))
                sceneLibraryMap.Add(key, entry.library);
        }
    }

    public void SetLibraryByScene(string sceneName)
    {
        SoundLibrary matchedLibrary;
        if (!string.IsNullOrEmpty(sceneName) && sceneLibraryMap.TryGetValue(sceneName, out matchedLibrary))
            CurrentLibrary = matchedLibrary;
        else
            CurrentLibrary = globalLibrary;

        if (CurrentLibrary != null)
            CurrentLibrary.Init(false);
    }

    public bool TryResolveSound(string soundName, out SoundData soundData, out AudioClip clip)
    {
        soundData = null;
        clip = null;

        if (string.IsNullOrEmpty(soundName))
            return false;

        if (CurrentLibrary != null && CurrentLibrary.TryGetSoundData(soundName, out soundData))
        {
            clip = CurrentLibrary.GetClipFromData(soundData);
            if (clip != null)
                return true;
        }

        if (globalLibrary != null && globalLibrary != CurrentLibrary && globalLibrary.TryGetSoundData(soundName, out soundData))
        {
            clip = globalLibrary.GetClipFromData(soundData);
            if (clip != null)
                return true;
        }

        return false;
    }

    public void PlayCutsceneSound(string soundName)
    {
        if (AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlayUISound(soundName, 1f, 1f);
    }
}