using UnityEngine;

public class AudioController : MonoBehaviour
{
    [Header("Audio Settings")]
    [SerializeField] private string soundName = "Name";
    [SerializeField] private bool is3D = true;
    [SerializeField] private bool isSharedNetworkSound = true;

    private NetworkAudioEmitter networkEmitter;
    private AudioSource activeLoopSource;

    private void Awake()
    {
        networkEmitter = GetComponent<NetworkAudioEmitter>();
        if (networkEmitter == null)
            networkEmitter = GetComponentInParent<NetworkAudioEmitter>();
    }

    public void SendAudio(bool loop = false, float volume = 1f, float pitch = 1f)
    {
        if (AudioManager.Instance == null)
            return;

        if (loop)
        {
            StopLoopingAudio();
            activeLoopSource = AudioManager.Instance.PlayLoopingSound(soundName, transform, volume, pitch);
            return;
        }

        PlayOneShot(soundName, volume, pitch);
    }

    public void StopLoopingAudio()
    {
        if (activeLoopSource != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.StopLoopingSound(activeLoopSource);
            activeLoopSource = null;
        }
    }

    public void PlaySoundFromAnimation(string eventSoundName)
    {
        if (string.IsNullOrEmpty(eventSoundName))
            return;

        PlayOneShot(eventSoundName, 1f, 1f);
    }

    private void PlayOneShot(string targetSoundName, float volume, float pitch)
    {
        if (isSharedNetworkSound && networkEmitter != null)
        {
            networkEmitter.PlaySharedSoundFromController(targetSoundName, transform.position, is3D, volume, pitch);
            return;
        }

        if (AudioManager.Instance == null)
            return;

        if (is3D)
            AudioManager.Instance.Play3DSound(targetSoundName, transform.position, volume, pitch);
        else
            AudioManager.Instance.Play2DSound(targetSoundName, volume, pitch);
    }
}