using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Source Sources")]
    [SerializeField] private AudioSource primaryMusicSource;
    [SerializeField] private AudioSource secondaryMusicSource;
    [SerializeField] private GameObject sfxSourcePrefab;
    [SerializeField] private GameObject uiSourcePrefab;

    [Header("Mixer Groups")]
    [SerializeField] private AudioMixerGroup musicGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private AudioMixerGroup uiGroup;

    [Header("Dependencies")]
    [SerializeField] private VolumeSettingsManager volumeManager;
    [SerializeField] private SoundLibraryManager libraryManager;

    private const int MaxSfxSources = 24;
    private const int MaxUiSources = 8;

    private readonly List<AudioSource> sfxSources = new List<AudioSource>();
    private readonly List<AudioSource> loopingSfxSources = new List<AudioSource>();
    private readonly List<AudioSource> uiSources = new List<AudioSource>();
    private readonly Dictionary<AudioSource, SoundData> activeLoopingSounds = new Dictionary<AudioSource, SoundData>();
    private readonly List<AudioSource> stoppedLoopingBuffer = new List<AudioSource>();

    private AudioSource activeMusicSource;
    private AudioSource fadingOutMusicSource;
    private Coroutine musicFadeCoroutine;
    private Coroutine musicDuckCoroutine;

    private float baseMusicVolume = 1f;
    private float musicDuckMultiplier = 1f;
    private float activeMusicFadeMultiplier = 1f;
    private float fadingOutMusicMultiplier = 0f;

    private int oldestSfxIndex = 0;
    private int oldestUiIndex = 0;

    public AudioSource MusicSourceComponent => activeMusicSource;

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

        ResolveDependencies();
        EnsureMusicSources();
        InitializeAudioMixerRouting();

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (volumeManager != null)
            volumeManager.ApplyAllVolumesToMixer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void Update()
    {
        UpdateActiveLoopingSounds();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CleanupDestroyedLoopingSources();
        HandleSceneMusicSource();
        InitializeAudioMixerRouting();
    }

    private void ResolveDependencies()
    {
        if (volumeManager == null)
        {
            volumeManager = GetComponent<VolumeSettingsManager>();
            if (volumeManager == null)
                volumeManager = VolumeSettingsManager.Instance;
        }

        if (libraryManager == null)
        {
            libraryManager = GetComponent<SoundLibraryManager>();
            if (libraryManager == null)
                libraryManager = SoundLibraryManager.Instance;
        }
    }

    private void EnsureMusicSources()
    {
        if (primaryMusicSource == null)
            primaryMusicSource = CreateChildAudioSource("MusicSource_A", musicGroup, true);

        if (secondaryMusicSource == null)
            secondaryMusicSource = CreateChildAudioSource("MusicSource_B", musicGroup, true);

        ConfigureMusicSourceDefaults(primaryMusicSource);
        ConfigureMusicSourceDefaults(secondaryMusicSource);

        if (activeMusicSource == null)
            activeMusicSource = primaryMusicSource;
    }

    private void ConfigureMusicSourceDefaults(AudioSource source)
    {
        if (source == null)
            return;

        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.priority = 0;
        source.ignoreListenerPause = true;
    }

    private void InitializeAudioMixerRouting()
    {
        if (primaryMusicSource != null && musicGroup != null)
            primaryMusicSource.outputAudioMixerGroup = musicGroup;

        if (secondaryMusicSource != null && musicGroup != null)
            secondaryMusicSource.outputAudioMixerGroup = musicGroup;

        for (int i = 0; i < sfxSources.Count; i++)
        {
            if (sfxSources[i] != null && sfxGroup != null)
                sfxSources[i].outputAudioMixerGroup = sfxGroup;
        }

        for (int i = 0; i < loopingSfxSources.Count; i++)
        {
            if (loopingSfxSources[i] != null && sfxGroup != null)
                loopingSfxSources[i].outputAudioMixerGroup = sfxGroup;
        }

        for (int i = 0; i < uiSources.Count; i++)
        {
            if (uiSources[i] != null && uiGroup != null)
                uiSources[i].outputAudioMixerGroup = uiGroup;
        }
    }

    private void HandleSceneMusicSource()
    {
        GameObject sceneMusicObj = GameObject.Find("MusicSource");
        if (sceneMusicObj == null)
            return;

        if (sceneMusicObj.transform.IsChildOf(transform))
            return;

        AudioSource sceneMusic = sceneMusicObj.GetComponent<AudioSource>();
        if (sceneMusic == null || sceneMusic.clip == null)
            return;

        AudioClip targetClip = sceneMusic.clip;
        bool shouldLoop = sceneMusic.loop;
        float targetVolume = sceneMusic.volume;

        sceneMusic.Stop();
        sceneMusic.enabled = false;

        if (activeMusicSource != null && activeMusicSource.isPlaying && activeMusicSource.clip == targetClip)
            return;

        baseMusicVolume = targetVolume;
        CrossfadeMusicFromClip(targetClip, 1f, shouldLoop);
    }

    private AudioSource CreateChildAudioSource(string objectName, AudioMixerGroup group, bool ignorePause)
    {
        GameObject obj = new GameObject(objectName);
        obj.transform.SetParent(transform, false);
        AudioSource source = obj.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = group;
        source.ignoreListenerPause = ignorePause;
        return source;
    }

    private AudioSource GetAvailableSfxSource()
    {
        for (int i = 0; i < sfxSources.Count; i++)
        {
            AudioSource candidate = sfxSources[i];
            if (candidate != null && !candidate.isPlaying)
                return candidate;
        }

        if (sfxSources.Count < MaxSfxSources)
        {
            AudioSource newSource;
            if (sfxSourcePrefab != null)
            {
                GameObject obj = Instantiate(sfxSourcePrefab, transform);
                newSource = obj.GetComponent<AudioSource>();
                if (newSource == null)
                    newSource = obj.AddComponent<AudioSource>();
            }
            else
                newSource = CreateChildAudioSource("PooledSFX_" + sfxSources.Count, sfxGroup, false);

            newSource.playOnAwake = false;
            if (sfxGroup != null)
                newSource.outputAudioMixerGroup = sfxGroup;

            sfxSources.Add(newSource);
            return newSource;
        }

        AudioSource oldest = sfxSources[oldestSfxIndex];
        oldestSfxIndex = (oldestSfxIndex + 1) % MaxSfxSources;
        return oldest;
    }

    private AudioSource GetAvailableUiSource()
    {
        for (int i = 0; i < uiSources.Count; i++)
        {
            AudioSource candidate = uiSources[i];
            if (candidate != null && !candidate.isPlaying)
                return candidate;
        }

        if (uiSources.Count < MaxUiSources)
        {
            AudioSource newSource;
            if (uiSourcePrefab != null)
            {
                GameObject obj = Instantiate(uiSourcePrefab, transform);
                newSource = obj.GetComponent<AudioSource>();
                if (newSource == null)
                    newSource = obj.AddComponent<AudioSource>();
            }
            else
                newSource = CreateChildAudioSource("PooledUI_" + uiSources.Count, uiGroup, true);

            newSource.playOnAwake = false;
            newSource.ignoreListenerPause = true;
            if (uiGroup != null)
                newSource.outputAudioMixerGroup = uiGroup;

            uiSources.Add(newSource);
            return newSource;
        }

        AudioSource oldest = uiSources[oldestUiIndex];
        oldestUiIndex = (oldestUiIndex + 1) % MaxUiSources;
        return oldest;
    }

    private AudioSource GetOrCreateLoopingSfxSource(string identifier)
    {
        for (int i = 0; i < loopingSfxSources.Count; i++)
        {
            AudioSource candidate = loopingSfxSources[i];
            if (candidate != null && !candidate.isPlaying)
                return candidate;
        }

        AudioSource created = CreateChildAudioSource("PooledLoopingSFX_" + identifier, sfxGroup, false);
        loopingSfxSources.Add(created);
        return created;
    }

    private bool TryResolveSound(string soundName, out SoundData soundData, out AudioClip clip)
    {
        soundData = null;
        clip = null;

        ResolveDependencies();
        if (libraryManager == null)
        {
            Debug.LogWarning("[AudioManager] SoundLibraryManager is missing. Cannot resolve sound: " + soundName);
            return false;
        }

        return libraryManager.TryResolveSound(soundName, out soundData, out clip);
    }

    private float ComputeFinalVolume(SoundData data, float volumeOverride)
    {
        if (Mathf.Approximately(volumeOverride, 1f))
            return data.defaultVolume;

        return volumeOverride * data.defaultVolume;
    }

    private float ComputeFinalPitch(SoundData data, float pitchOverride)
    {
        float basePitch;
        if (Mathf.Approximately(pitchOverride, 1f))
            basePitch = data.defaultPitch;
        else
            basePitch = pitchOverride;

        if (data.randomizePitchOnSingleClip && data.IsSingleClip() && data.pitchVariation > 0f)
        {
            float minPitch = 1f - data.pitchVariation;
            float maxPitch = 1f + data.pitchVariation;
            basePitch *= Random.Range(minPitch, maxPitch);
        }

        return basePitch;
    }

    public void Play2DSound(string soundName, float volume = 1f, float pitch = 1f)
    {
        SoundData soundData;
        AudioClip clip;
        if (!TryResolveSound(soundName, out soundData, out clip))
            return;

        float finalVolume = ComputeFinalVolume(soundData, volume);
        float finalPitch = ComputeFinalPitch(soundData, pitch);

        AudioSource source = GetAvailableSfxSource();
        ConfigureOneShotSource(source, clip, transform.position, finalVolume, finalPitch, 0f, soundData.priority, soundData.minDistance, soundData.maxDistance);
        source.loop = soundData.loop;
        source.Play();
    }

    public void Play3DSound(string soundName, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        SoundData soundData;
        AudioClip clip;
        if (!TryResolveSound(soundName, out soundData, out clip))
            return;

        float finalVolume = ComputeFinalVolume(soundData, volume);
        float finalPitch = ComputeFinalPitch(soundData, pitch);

        float blend = soundData.spatialBlend;
        if (blend <= 0f)
            blend = 1f;

        AudioSource source = GetAvailableSfxSource();
        ConfigureOneShotSource(source, clip, position, finalVolume, finalPitch, blend, soundData.priority, soundData.minDistance, soundData.maxDistance);
        source.loop = false;
        source.Play();
    }

    public void Play3DSoundFromClip(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f, float spatialBlend = 1f, int priority = 128)
    {
        if (clip == null)
            return;

        AudioSource source = GetAvailableSfxSource();
        ConfigureOneShotSource(source, clip, position, volume, pitch, spatialBlend, priority, 1f, 25f);
        source.loop = false;
        source.Play();
    }

    public AudioSource PlayLoopingSound(string soundName, Transform parent, float volume = 1f, float pitch = 1f)
    {
        SoundData soundData;
        AudioClip clip;
        if (!TryResolveSound(soundName, out soundData, out clip))
            return null;

        float finalVolume = ComputeFinalVolume(soundData, volume);
        float finalPitch = ComputeFinalPitch(soundData, pitch);

        AudioSource chosenSource = GetOrCreateLoopingSfxSource(soundName);
        if (parent != null)
        {
            chosenSource.transform.SetParent(parent, false);
            chosenSource.transform.localPosition = Vector3.zero;
        }
        else
        {
            chosenSource.transform.SetParent(transform, false);
            chosenSource.transform.position = Vector3.zero;
        }

        chosenSource.clip = clip;
        chosenSource.volume = finalVolume;
        chosenSource.pitch = finalPitch;
        chosenSource.spatialBlend = soundData.spatialBlend;
        chosenSource.priority = soundData.priority;
        chosenSource.minDistance = soundData.minDistance;
        chosenSource.maxDistance = soundData.maxDistance;
        chosenSource.rolloffMode = AudioRolloffMode.Linear;
        chosenSource.loop = true;
        chosenSource.Play();

        activeLoopingSounds[chosenSource] = soundData;
        return chosenSource;
    }

    public AudioSource PlayLooping2DSound(string soundName, Transform parent, float volume = 1f, float pitch = 1f)
    {
        return PlayLoopingSound(soundName, parent, volume, pitch);
    }

    public void StopLoopingSound(AudioSource source)
    {
        if (source == null)
            return;

        activeLoopingSounds.Remove(source);
        source.Stop();
        source.clip = null;
        source.loop = false;
        source.transform.SetParent(transform, false);
        source.transform.localPosition = Vector3.zero;
    }

    public void StopLooping2DSound(AudioSource source)
    {
        StopLoopingSound(source);
    }

    public void PlayUISound(string soundName, float volume = 1f, float pitch = 1f)
    {
        SoundData soundData;
        AudioClip clip;
        if (!TryResolveSound(soundName, out soundData, out clip))
            return;

        float finalVolume = ComputeFinalVolume(soundData, volume);
        float finalPitch = ComputeFinalPitch(soundData, pitch);

        AudioSource source = GetAvailableUiSource();
        source.transform.SetParent(transform, false);
        source.transform.localPosition = Vector3.zero;
        source.clip = clip;
        source.volume = finalVolume;
        source.pitch = finalPitch;
        source.spatialBlend = 0f;
        source.priority = soundData.priority;
        source.loop = false;
        source.Play();
    }

    public void PlayUISoundFromClip(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null)
            return;

        AudioSource source = GetAvailableUiSource();
        source.transform.SetParent(transform, false);
        source.transform.localPosition = Vector3.zero;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = 0f;
        source.priority = 64;
        source.loop = false;
        source.Play();
    }

    public void PlayNewMusic(AudioClip newMusic, bool loop = true, float volume = 1f)
    {
        if (newMusic == null)
            return;

        EnsureMusicSources();
        StopMusicFadeCoroutine();

        if (fadingOutMusicSource != null)
        {
            fadingOutMusicSource.Stop();
            fadingOutMusicSource = null;
        }

        baseMusicVolume = Mathf.Clamp01(volume);
        activeMusicFadeMultiplier = 1f;
        fadingOutMusicMultiplier = 0f;

        activeMusicSource.Stop();
        activeMusicSource.clip = newMusic;
        activeMusicSource.loop = loop;
        activeMusicSource.priority = 0;
        ApplyMusicSourceVolumes();
        activeMusicSource.Play();
    }

    public void PlayMusic(string soundName, bool loop = true)
    {
        SoundData soundData;
        AudioClip clip;
        if (!TryResolveSound(soundName, out soundData, out clip))
            return;

        PlayNewMusic(clip, loop, soundData.defaultVolume);
    }

    public void CrossfadeMusic(string soundName, float duration = 1f, bool loopNewMusic = true)
    {
        SoundData soundData;
        AudioClip newClip;
        if (!TryResolveSound(soundName, out soundData, out newClip))
            return;

        baseMusicVolume = soundData.defaultVolume;
        CrossfadeMusicFromClip(newClip, duration, loopNewMusic);
    }

    public void CrossfadeMusicFromClip(AudioClip newClip, float duration = 1f, bool loopNewMusic = true)
    {
        if (newClip == null)
            return;

        EnsureMusicSources();

        if (activeMusicSource.isPlaying && activeMusicSource.clip == newClip)
            return;

        if (duration <= 0.01f || !activeMusicSource.isPlaying)
        {
            PlayNewMusic(newClip, loopNewMusic, baseMusicVolume);
            return;
        }

        StopMusicFadeCoroutine();
        musicFadeCoroutine = StartCoroutine(CrossfadeMusicCoroutine(newClip, duration, loopNewMusic));
    }

    public void StopMusic()
    {
        StopMusicFadeCoroutine();
        if (primaryMusicSource != null)
            primaryMusicSource.Stop();

        if (secondaryMusicSource != null)
            secondaryMusicSource.Stop();
    }

    public void DuckMusic(float targetLinearMultiplier = 0.25f, float duration = 0.5f)
    {
        if (musicDuckCoroutine != null)
            StopCoroutine(musicDuckCoroutine);

        musicDuckCoroutine = StartCoroutine(DuckMusicCoroutine(Mathf.Clamp01(targetLinearMultiplier), duration));
    }

    public void RestoreMusic(float duration = 0.5f)
    {
        if (musicDuckCoroutine != null)
            StopCoroutine(musicDuckCoroutine);

        musicDuckCoroutine = StartCoroutine(DuckMusicCoroutine(1f, duration));
    }

    public void StopAllSFX()
    {
        activeLoopingSounds.Clear();

        for (int i = 0; i < sfxSources.Count; i++)
        {
            if (sfxSources[i] != null)
                sfxSources[i].Stop();
        }

        for (int i = 0; i < loopingSfxSources.Count; i++)
        {
            if (loopingSfxSources[i] != null)
            {
                loopingSfxSources[i].Stop();
                loopingSfxSources[i].transform.SetParent(transform, false);
                loopingSfxSources[i].transform.localPosition = Vector3.zero;
            }
        }
    }

    public bool IsMusicPlaying()
    {
        return activeMusicSource != null && activeMusicSource.isPlaying;
    }

    private void ConfigureOneShotSource(AudioSource source, AudioClip clip, Vector3 position, float volume, float pitch, float spatialBlend, int priority, float minDistance, float maxDistance)
    {
        source.transform.SetParent(transform, false);
        source.transform.position = position;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = spatialBlend;
        source.priority = priority;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.rolloffMode = AudioRolloffMode.Linear;
    }

    private void UpdateActiveLoopingSounds()
    {
        if (activeLoopingSounds.Count == 0)
            return;

        stoppedLoopingBuffer.Clear();

        foreach (KeyValuePair<AudioSource, SoundData> kvp in activeLoopingSounds)
        {
            AudioSource source = kvp.Key;
            if (source == null || !source.isPlaying)
                stoppedLoopingBuffer.Add(source);
        }

        for (int i = 0; i < stoppedLoopingBuffer.Count; i++)
        {
            AudioSource stopped = stoppedLoopingBuffer[i];
            activeLoopingSounds.Remove(stopped);
            if (stopped != null)
            {
                stopped.clip = null;
                stopped.loop = false;
                stopped.transform.SetParent(transform, false);
                stopped.transform.localPosition = Vector3.zero;
            }
        }
    }

    private void CleanupDestroyedLoopingSources()
    {
        for (int i = loopingSfxSources.Count - 1; i >= 0; i--)
        {
            if (loopingSfxSources[i] == null)
                loopingSfxSources.RemoveAt(i);
        }

        UpdateActiveLoopingSounds();
    }

    private void StopMusicFadeCoroutine()
    {
        if (musicFadeCoroutine != null)
        {
            StopCoroutine(musicFadeCoroutine);
            musicFadeCoroutine = null;
        }
    }

    private IEnumerator CrossfadeMusicCoroutine(AudioClip newClip, float duration, bool loopNewMusic)
    {
        AudioSource incomingSource;
        if (activeMusicSource == primaryMusicSource)
            incomingSource = secondaryMusicSource;
        else
            incomingSource = primaryMusicSource;

        AudioSource outgoingSource = activeMusicSource;
        activeMusicSource = incomingSource;
        fadingOutMusicSource = outgoingSource;

        incomingSource.Stop();
        incomingSource.clip = newClip;
        incomingSource.loop = loopNewMusic;
        incomingSource.priority = 0;

        float startOutMultiplier = activeMusicFadeMultiplier;
        activeMusicFadeMultiplier = 0f;
        fadingOutMusicMultiplier = startOutMultiplier;
        ApplyMusicSourceVolumes();
        incomingSource.Play();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            activeMusicFadeMultiplier = Mathf.Lerp(0f, 1f, t);
            fadingOutMusicMultiplier = Mathf.Lerp(startOutMultiplier, 0f, t);
            ApplyMusicSourceVolumes();

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        activeMusicFadeMultiplier = 1f;
        fadingOutMusicMultiplier = 0f;
        ApplyMusicSourceVolumes();

        if (outgoingSource != null)
        {
            outgoingSource.Stop();
            outgoingSource.clip = null;
        }

        fadingOutMusicSource = null;
        musicFadeCoroutine = null;
    }

    private IEnumerator DuckMusicCoroutine(float targetMultiplier, float duration)
    {
        float startMultiplier = musicDuckMultiplier;
        if (duration <= 0.01f)
        {
            musicDuckMultiplier = targetMultiplier;
            ApplyMusicSourceVolumes();
            musicDuckCoroutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            musicDuckMultiplier = Mathf.Lerp(startMultiplier, targetMultiplier, t);
            ApplyMusicSourceVolumes();

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        musicDuckMultiplier = targetMultiplier;
        ApplyMusicSourceVolumes();
        musicDuckCoroutine = null;
    }

    private void ApplyMusicSourceVolumes()
    {
        float effectiveBase = baseMusicVolume * musicDuckMultiplier;

        if (activeMusicSource != null)
            activeMusicSource.volume = effectiveBase * activeMusicFadeMultiplier;

        if (fadingOutMusicSource != null)
            fadingOutMusicSource.volume = effectiveBase * fadingOutMusicMultiplier;
    }
}