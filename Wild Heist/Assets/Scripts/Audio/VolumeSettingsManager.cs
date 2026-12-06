using System;
using UnityEngine;
using UnityEngine.Audio;

public class VolumeSettingsManager : MonoBehaviour
{
    public static VolumeSettingsManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private AudioMixer audioMixer;

    public const string MasterVolumeParam = "MasterVolume";
    public const string MusicVolumeParam = "MusicVolume";
    public const string SFXVolumeParam = "SFXVolume";
    public const string UIVolumeParam = "UIVolume";

    private const string MasterPrefKey = "Audio_MasterVolume";
    private const string MusicPrefKey = "Audio_MusicVolume";
    private const string SFXPrefKey = "Audio_SFXVolume";
    private const string UIPrefKey = "Audio_UIVolume";

    private float masterVolume = 1f;
    private float musicVolume = 1f;
    private float sfxVolume = 1f;
    private float uiVolume = 1f;

    public float MasterVolume => masterVolume;
    public float MusicVolume => musicVolume;
    public float SFXVolume => sfxVolume;
    public float UIVolume => uiVolume;
    public AudioMixer MainAudioMixer => audioMixer;

    public event Action OnVolumeChanged;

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

        LoadSavedVolumes();
    }

    private void Start()
    {
        ApplyAllVolumesToMixer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void SetAudioMixer(AudioMixer mixer)
    {
        audioMixer = mixer;
        ApplyAllVolumesToMixer();
    }

    private void LoadSavedVolumes()
    {
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterPrefKey, 1f));
        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefKey, 1f));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SFXPrefKey, 1f));
        uiVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(UIPrefKey, 1f));

        ApplyAllVolumesToMixer();
        if (OnVolumeChanged != null)
            OnVolumeChanged.Invoke();
    }

    public void ApplyAllVolumesToMixer()
    {
        SetVolumeInternal(MasterVolumeParam, masterVolume);
        SetVolumeInternal(MusicVolumeParam, musicVolume);
        SetVolumeInternal(SFXVolumeParam, sfxVolume);
        SetVolumeInternal(UIVolumeParam, uiVolume);
    }

    public void SetMasterVolume(float volume)
    {
        masterVolume = Mathf.Clamp01(volume);
        SetVolumeInternal(MasterVolumeParam, masterVolume);
        PlayerPrefs.SetFloat(MasterPrefKey, masterVolume);
        PlayerPrefs.Save();

        if (OnVolumeChanged != null)
            OnVolumeChanged.Invoke();
    }

    public void SetMusicVolume(float volume)
    {
        musicVolume = Mathf.Clamp01(volume);
        SetVolumeInternal(MusicVolumeParam, musicVolume);
        PlayerPrefs.SetFloat(MusicPrefKey, musicVolume);
        PlayerPrefs.Save();

        if (OnVolumeChanged != null)
            OnVolumeChanged.Invoke();
    }

    public void SetSFXVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        SetVolumeInternal(SFXVolumeParam, sfxVolume);
        PlayerPrefs.SetFloat(SFXPrefKey, sfxVolume);
        PlayerPrefs.Save();

        if (OnVolumeChanged != null)
            OnVolumeChanged.Invoke();
    }

    public void SetUIVolume(float volume)
    {
        uiVolume = Mathf.Clamp01(volume);
        SetVolumeInternal(UIVolumeParam, uiVolume);
        PlayerPrefs.SetFloat(UIPrefKey, uiVolume);
        PlayerPrefs.Save();

        if (OnVolumeChanged != null)
            OnVolumeChanged.Invoke();
    }

    private void SetVolumeInternal(string parameterName, float linearVolume)
    {
        if (audioMixer == null) return;

        audioMixer.SetFloat(parameterName, LinearToDecibel(linearVolume));
    }

    private float LinearToDecibel(float linearVolume)
    {
        if (linearVolume <= 0.0001f)
            return -80f;

        return 20f * Mathf.Log10(linearVolume);
    }
}