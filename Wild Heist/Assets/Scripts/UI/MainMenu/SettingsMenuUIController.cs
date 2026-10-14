using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
            [SerializeField] private Selectable firstOption;

            public GameObject Page => page;
            public JuicyUIButton Button => button;
            public Selectable FirstOption => firstOption;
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

        private TabView[] tabs;
        private TabView currentTab;

        private void Awake()
        {
            tabs = new[] { gameplayTab, graphicsTab, audioTab, controlsTab };
        }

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

        public void ShowNextTab()
        {
            CycleTab(1);
        }

        public void ShowPreviousTab()
        {
            CycleTab(-1);
        }

        public void HideOpenTabHighlight()
        {
            SetOpenTabHighlight(false);
        }

        public void ShowOpenTabHighlight()
        {
            SetOpenTabHighlight(true);
        }

        public void EnterSelectedTab()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                return;

            GameObject selected = eventSystem.currentSelectedGameObject;
            TabView tab = Array.Find(tabs, t => t.Button != null && t.Button.gameObject == selected) ?? currentTab;
            if (tab == null)
                return;

            ShowTab(tab);

            if (tab.FirstOption != null && tab.FirstOption.IsActive())
                eventSystem.SetSelectedGameObject(tab.FirstOption.gameObject);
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

        private void CycleTab(int direction)
        {
            int currentIndex = Array.IndexOf(tabs, currentTab);
            TabView nextTab = tabs[(currentIndex + direction + tabs.Length) % tabs.Length];
            ShowTab(nextTab);

            if (nextTab.Button != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(nextTab.Button.gameObject);
        }

        private void SetOpenTabHighlight(bool visible)
        {
            if (currentTab != null && currentTab.Button != null)
                currentTab.Button.SetSelected(visible);
        }

        private void ShowTab(TabView selectedTab)
        {
            currentTab = selectedTab;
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
