using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WildHeist.UI
{
    /// <summary>
    /// Controls the settings-menu presentation, V-Sync, screen resolution, and
    /// master volume. The remaining controls are visual placeholders.
    /// </summary>
    public sealed class SettingsMenuUIController : MonoBehaviour
    {
        [Serializable]
        private sealed class TabView
        {
            [SerializeField] private GameObject page;
            [SerializeField] private JuicyUIButton button;

            public GameObject Page => page;
            public JuicyUIButton Button => button;
        }

        [Header("Tabs")]
        [SerializeField] private TabView gameplayTab = new TabView();
        [SerializeField] private TabView graphicsTab = new TabView();
        [SerializeField] private TabView audioTab = new TabView();
        [SerializeField] private TabView controlsTab = new TabView();

        [Header("Functional Graphics Options")]
        [SerializeField] private Toggle vSyncToggle;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Vector2Int[] resolutionOptions;

        [Header("Functional Audio Options")]
        [SerializeField] private Slider masterVolumeSlider;

        private void OnEnable()
        {
            SyncFunctionalOptions();
            ShowGameplay();
        }

        public void ShowGameplay()
        {
            ShowTab(gameplayTab);
        }

        public void ShowGraphics()
        {
            ShowTab(graphicsTab);
        }

        public void ShowAudio()
        {
            ShowTab(audioTab);
        }

        public void ShowControls()
        {
            ShowTab(controlsTab);
        }

        public void SetVSync(bool enabled)
        {
            QualitySettings.vSyncCount = enabled ? 1 : 0;
        }

        public void SetResolution(int optionIndex)
        {
            if (resolutionOptions == null || optionIndex < 0 || optionIndex >= resolutionOptions.Length)
                return;

            Vector2Int resolution = resolutionOptions[optionIndex];
            Screen.SetResolution(resolution.x, resolution.y, Screen.fullScreenMode);
        }

        public void SetMasterVolume(float value)
        {
            AudioListener.volume = Mathf.Clamp01(value);
        }

        private void SyncFunctionalOptions()
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.SetValueWithoutNotify(AudioListener.volume);

            if (vSyncToggle != null)
                vSyncToggle.SetIsOnWithoutNotify(QualitySettings.vSyncCount > 0);

            if (resolutionDropdown == null || resolutionOptions == null)
                return;

            int currentIndex = 0;
            int smallestDistance = int.MaxValue;

            for (int i = 0; i < resolutionOptions.Length; i++)
            {
                Vector2Int option = resolutionOptions[i];
                int distance = Mathf.Abs(option.x - Screen.width) + Mathf.Abs(option.y - Screen.height);
                if (distance < smallestDistance)
                {
                    smallestDistance = distance;
                    currentIndex = i;
                }
            }

            resolutionDropdown.SetValueWithoutNotify(currentIndex);
            resolutionDropdown.RefreshShownValue();
        }

        private void ShowTab(TabView selectedTab)
        {
            SetTabState(gameplayTab, gameplayTab == selectedTab);
            SetTabState(graphicsTab, graphicsTab == selectedTab);
            SetTabState(audioTab, audioTab == selectedTab);
            SetTabState(controlsTab, controlsTab == selectedTab);
        }

        private static void SetTabState(TabView tab, bool isActive)
        {
            if (tab == null)
                return;

            if (tab.Page != null)
                tab.Page.SetActive(isActive);

            if (tab.Button != null)
                tab.Button.SetSelected(isActive);
        }
    }
}
