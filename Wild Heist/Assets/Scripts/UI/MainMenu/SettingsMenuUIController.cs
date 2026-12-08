using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WildHeist.Localization;

namespace WildHeist.UI
{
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

        [Header("Functional Gameplay Options")]
        [SerializeField] private TMP_Dropdown languageDropdown;

        [Header("Functional Graphics Options")]
        [SerializeField] private Toggle vSyncToggle;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Vector2Int[] resolutionOptions;

        [Header("Functional Audio Options")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Slider uiVolumeSlider;

        private TabView[] tabs;
        private TabView currentTab;

        private void Awake()
        {
            tabs = new[] { gameplayTab, graphicsTab, audioTab, controlsTab };
        }

        private void OnEnable()
        {
            BindAudioSliderListeners();
            BindLanguageListener();
            SyncFunctionalOptions();
            ShowGameplay();
        }

        private void OnDisable()
        {
            UnbindAudioSliderListeners();
            UnbindLanguageListener();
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

        public void SetLanguage(int optionIndex)
        {
            if (LanguageSettingsManager.Instance != null)
                LanguageSettingsManager.Instance.SetLanguageByIndex(optionIndex);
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
            float clamped = Mathf.Clamp01(value);
            if (VolumeSettingsManager.Instance != null)
            {
                VolumeSettingsManager.Instance.SetMasterVolume(clamped);
                return;
            }

            AudioListener.volume = clamped;
        }

        public void SetMusicVolume(float value)
        {
            if (VolumeSettingsManager.Instance != null)
                VolumeSettingsManager.Instance.SetMusicVolume(Mathf.Clamp01(value));
        }

        public void SetSFXVolume(float value)
        {
            if (VolumeSettingsManager.Instance != null)
                VolumeSettingsManager.Instance.SetSFXVolume(Mathf.Clamp01(value));
        }

        public void SetUIVolume(float value)
        {
            if (VolumeSettingsManager.Instance != null)
                VolumeSettingsManager.Instance.SetUIVolume(Mathf.Clamp01(value));
        }

        private void BindAudioSliderListeners()
        {
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
                masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
            }

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.onValueChanged.RemoveListener(SetMusicVolume);
                musicVolumeSlider.onValueChanged.AddListener(SetMusicVolume);
            }

            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.onValueChanged.RemoveListener(SetSFXVolume);
                sfxVolumeSlider.onValueChanged.AddListener(SetSFXVolume);
            }

            if (uiVolumeSlider != null)
            {
                uiVolumeSlider.onValueChanged.RemoveListener(SetUIVolume);
                uiVolumeSlider.onValueChanged.AddListener(SetUIVolume);
            }
        }

        private void UnbindAudioSliderListeners()
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);

            if (musicVolumeSlider != null)
                musicVolumeSlider.onValueChanged.RemoveListener(SetMusicVolume);

            if (sfxVolumeSlider != null)
                sfxVolumeSlider.onValueChanged.RemoveListener(SetSFXVolume);

            if (uiVolumeSlider != null)
                uiVolumeSlider.onValueChanged.RemoveListener(SetUIVolume);
        }

        private void BindLanguageListener()
        {
            if (languageDropdown != null)
            {
                languageDropdown.onValueChanged.RemoveListener(SetLanguage);
                languageDropdown.onValueChanged.AddListener(SetLanguage);
            }

            if (LanguageSettingsManager.Instance != null)
            {
                LanguageSettingsManager.Instance.OnLanguageChanged -= HandleLanguageChanged;
                LanguageSettingsManager.Instance.OnLanguageChanged += HandleLanguageChanged;
            }
        }

        private void UnbindLanguageListener()
        {
            if (languageDropdown != null)
                languageDropdown.onValueChanged.RemoveListener(SetLanguage);

            if (LanguageSettingsManager.Instance != null)
                LanguageSettingsManager.Instance.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string _)
        {
            SyncLanguageDropdown();
        }

        private void SyncLanguageDropdown()
        {
            if (languageDropdown == null)
                return;

            LanguageSettingsManager manager = LanguageSettingsManager.Instance;
            if (manager == null)
                return;

            IReadOnlyList<LanguageSettingsManager.LanguageOption> languages = manager.Languages;
            if (languageDropdown.options.Count != languages.Count)
            {
                List<string> optionLabels = new List<string>(languages.Count);
                for (int i = 0; i < languages.Count; i++)
                    optionLabels.Add(languages[i].displayName);

                languageDropdown.ClearOptions();
                languageDropdown.AddOptions(optionLabels);
            }

            languageDropdown.SetValueWithoutNotify(manager.CurrentLanguageIndex);
            languageDropdown.RefreshShownValue();
        }

        private void SyncFunctionalOptions()
        {
            SyncLanguageDropdown();

            if (VolumeSettingsManager.Instance != null)
            {
                if (masterVolumeSlider != null)
                    masterVolumeSlider.SetValueWithoutNotify(VolumeSettingsManager.Instance.MasterVolume);

                if (musicVolumeSlider != null)
                    musicVolumeSlider.SetValueWithoutNotify(VolumeSettingsManager.Instance.MusicVolume);

                if (sfxVolumeSlider != null)
                    sfxVolumeSlider.SetValueWithoutNotify(VolumeSettingsManager.Instance.SFXVolume);

                if (uiVolumeSlider != null)
                    uiVolumeSlider.SetValueWithoutNotify(VolumeSettingsManager.Instance.UIVolume);
            }
            else if (masterVolumeSlider != null)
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