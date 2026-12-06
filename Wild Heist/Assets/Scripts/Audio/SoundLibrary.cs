using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SoundLibrary", menuName = "Scriptables/Audio/Sound Library")]
public class SoundLibrary : ScriptableObject
{
    [Header("Sounds")]
    [SerializeField] private List<SoundData> sounds = new List<SoundData>();

    private Dictionary<string, SoundData> soundDict;

    public void Init(bool forceRebuild = false)
    {
        if (sounds == null)
            sounds = new List<SoundData>();

        if (soundDict == null || soundDict.Count != sounds.Count || forceRebuild)
        {
            soundDict = new Dictionary<string, SoundData>(sounds.Count);
            for (int i = 0; i < sounds.Count; i++)
            {
                SoundData sound = sounds[i];
                if (sound == null || string.IsNullOrEmpty(sound.name))
                    continue;

                string safeName = sound.name.Trim();
                if (!soundDict.ContainsKey(safeName))
                    soundDict.Add(safeName, sound);
            }
        }
    }

    public bool TryGetSoundData(string soundName, out SoundData soundData)
    {
        soundData = null;
        if (string.IsNullOrEmpty(soundName))
            return false;

        string trimmedName = soundName.Trim();
        Init(false);

        if (!soundDict.TryGetValue(trimmedName, out soundData))
        {
            Init(true);
            return soundDict.TryGetValue(trimmedName, out soundData);
        }

        return true;
    }

    public SoundData GetSoundData(string soundName)
    {
        SoundData sound;
        if (TryGetSoundData(soundName, out sound))
            return sound;

        return null;
    }

    public AudioClip GetClip(string soundName)
    {
        SoundData sound;
        if (!TryGetSoundData(soundName, out sound))
            return null;

        return GetClipFromData(sound);
    }

    public AudioClip GetClipFromData(SoundData sound)
    {
        if (sound == null)
            return null;

        if (sound.clips != null && sound.clips.Count > 0)
        {
            int validCount = 0;
            for (int i = 0; i < sound.clips.Count; i++)
            {
                if (sound.clips[i] != null)
                    validCount++;
            }

            if (validCount > 0)
            {
                int targetIndex = Random.Range(0, validCount);
                int currentValid = 0;
                for (int i = 0; i < sound.clips.Count; i++)
                {
                    if (sound.clips[i] != null)
                    {
                        if (currentValid == targetIndex)
                            return sound.clips[i];
                        
                        currentValid++;
                    }
                }
            }
        }

        return sound.clip;
    }
}