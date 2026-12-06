using UnityEngine;

public class AudioTrigger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private string fallbackSoundName;
    [SerializeField] private bool is3D = true;

    public void PlaySound()
    {
        if (audioSource != null)
        {
            if (!audioSource.isPlaying)
                audioSource.Play();
            
            return;
        }

        if (!string.IsNullOrEmpty(fallbackSoundName) && AudioManager.Instance != null)
        {
            if (is3D)
                AudioManager.Instance.Play3DSound(fallbackSoundName, transform.position, 1f, 1f);
            else
                AudioManager.Instance.Play2DSound(fallbackSoundName, 1f, 1f);
        }
    }
}