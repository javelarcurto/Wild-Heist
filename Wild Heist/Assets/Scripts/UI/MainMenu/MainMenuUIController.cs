using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace WildHeist.UI
{
    /// <summary>
    /// Owns the non-networked main-menu views: settings and quit, while delegating
    /// match creation/joining to MultiplayerUIController.
    /// Button clicks are configured via Unity Inspector events.
    /// </summary>
    public sealed class MainMenuUIController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject matchPanel;
        [SerializeField] private GameObject joinMatchPanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Settings")]
        [SerializeField] private Slider masterVolumeSlider;

        [Header("References")]
        [SerializeField] private MultiplayerUIController multiplayerUIController;

        private void Start()
        {
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.SetValueWithoutNotify(AudioListener.volume);
            }

            ShowMainMenu();
        }

        public void ShowMainMenu()
        {
            if (settingsPanel != null)
                settingsPanel.SetActive(false);

            if (multiplayerUIController != null)
                multiplayerUIController.ShowMainMenuPanel();
            else
            {
                SetActive(mainMenuPanel, true);
                SetActive(matchPanel, false);
                SetActive(joinMatchPanel, false);
            }
        }

        public void ShowSettings()
        {
            if (multiplayerUIController != null)
                multiplayerUIController.HideAllPanels();
            else
            {
                SetActive(mainMenuPanel, false);
                SetActive(matchPanel, false);
                SetActive(joinMatchPanel, false);
            }

            SetActive(settingsPanel, true);
        }

        public void SetMasterVolume(float value)
        {
            AudioListener.volume = Mathf.Clamp01(value);
        }

        public void QuitApplication()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetActive(GameObject target, bool active)
        {
            if (target != null)
                target.SetActive(active);
        }
    }
}
