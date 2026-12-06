using UnityEngine;

public static class AudioSystemBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAudioSystemExists()
    {
        if (AudioManager.Instance != null && VolumeSettingsManager.Instance != null && SoundLibraryManager.Instance != null)
            return;

        GameObject root = null;
        if (AudioManager.Instance != null)
            root = AudioManager.Instance.gameObject;
        
        else if (VolumeSettingsManager.Instance != null)
            root = VolumeSettingsManager.Instance.gameObject;
        
        else if (SoundLibraryManager.Instance != null)
            root = SoundLibraryManager.Instance.gameObject;
        
        else
        {
            root = new GameObject("AudioManager");
            Object.DontDestroyOnLoad(root);
        }

        if (VolumeSettingsManager.Instance == null)
        {
            root.AddComponent<VolumeSettingsManager>();
            Debug.LogWarning("[AudioSystemBootstrap] AudioManager prefab was not found in the initial scene. Created a fallback VolumeSettingsManager without AudioMixer reference. Place Assets/Prefabs/Audio/AudioSystem.prefab in MainMenu.");
        }

        if (SoundLibraryManager.Instance == null)
            root.AddComponent<SoundLibraryManager>();

        if (AudioManager.Instance == null)
            root.AddComponent<AudioManager>();
    }
}