using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;

namespace WildHeist.Localization
{
    /// <summary>
    /// Manages local language selection and PlayerPrefs persistence independently per client.
    /// Defaults to English ("en") when no saved preference exists.
    /// </summary>
    public sealed class LanguageSettingsManager : MonoBehaviour
    {
        [Serializable]
        public struct LanguageOption
        {
            public string localeCode;
            public string displayName;

            public LanguageOption(string localeCode, string displayName)
            {
                this.localeCode = localeCode;
                this.displayName = displayName;
            }
        }

        public const string LocalePrefKey = "WildHeist.LocaleCode";
        public const string DefaultLocaleCode = "en";

        private static readonly LanguageOption[] SupportedLanguages =
        {
            new LanguageOption("en", "English"),
            new LanguageOption("pt-BR", "Portugu\u00EAs (Brasil)")
        };

        public static LanguageSettingsManager Instance { get; private set; }

        public event Action<string> OnLanguageChanged;

        private string currentLocaleCode = DefaultLocaleCode;
        private bool isInitialized;
        private Coroutine applyCoroutine;

        public IReadOnlyList<LanguageOption> Languages => SupportedLanguages;
        public string CurrentLocaleCode => currentLocaleCode;
        public int CurrentLanguageIndex => GetIndexForLocaleCode(currentLocaleCode);
        public bool IsInitialized => isInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null)
                return;

            GameObject go = new GameObject(nameof(LanguageSettingsManager));
            Instance = go.AddComponent<LanguageSettingsManager>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            LoadSavedLanguage();
            ApplyLocale(currentLocaleCode, savePreference: false);
        }

        public void SetLanguageByIndex(int index)
        {
            if (index < 0 || index >= SupportedLanguages.Length)
                return;

            SetLanguage(SupportedLanguages[index].localeCode);
        }

        public void SetLanguage(string localeCode)
        {
            string normalized = NormalizeLocaleCode(localeCode);
            ApplyLocale(normalized, savePreference: true);
        }

        public int GetIndexForLocaleCode(string localeCode)
        {
            for (int i = 0; i < SupportedLanguages.Length; i++)
            {
                if (string.Equals(SupportedLanguages[i].localeCode, localeCode, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return 0;
        }

        public static void RefreshAllLocalizedTexts()
        {
            LocalizeStringEvent[] events = FindObjectsByType<LocalizeStringEvent>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            for (int i = 0; i < events.Length; i++)
            {
                if (events[i] != null)
                    events[i].RefreshString();
            }
        }

        private void LoadSavedLanguage()
        {
            string saved = PlayerPrefs.GetString(LocalePrefKey, DefaultLocaleCode);
            currentLocaleCode = NormalizeLocaleCode(saved);
        }

        private void ApplyLocale(string localeCode, bool savePreference)
        {
            currentLocaleCode = localeCode;

            if (savePreference)
            {
                PlayerPrefs.SetString(LocalePrefKey, currentLocaleCode);
                PlayerPrefs.Save();
            }

            if (applyCoroutine != null)
                StopCoroutine(applyCoroutine);

            applyCoroutine = StartCoroutine(ApplyLocaleRoutine(currentLocaleCode));
        }

        private IEnumerator ApplyLocaleRoutine(string localeCode)
        {
            if (!LocalizationSettings.InitializationOperation.IsDone)
                yield return LocalizationSettings.InitializationOperation;

            Locale targetLocale = LocalizationSettings.AvailableLocales?.GetLocale(localeCode);
            if (targetLocale == null && !string.Equals(localeCode, DefaultLocaleCode, StringComparison.OrdinalIgnoreCase))
                targetLocale = LocalizationSettings.AvailableLocales?.GetLocale(DefaultLocaleCode);

            if (targetLocale != null)
            {
                if (LocalizationSettings.SelectedLocale != targetLocale)
                    LocalizationSettings.SelectedLocale = targetLocale;

                currentLocaleCode = targetLocale.Identifier.Code;
            }

            isInitialized = true;
            RefreshAllLocalizedTexts();
            OnLanguageChanged?.Invoke(currentLocaleCode);
            applyCoroutine = null;
        }

        private static string NormalizeLocaleCode(string localeCode)
        {
            if (string.IsNullOrWhiteSpace(localeCode))
                return DefaultLocaleCode;

            for (int i = 0; i < SupportedLanguages.Length; i++)
            {
                if (string.Equals(SupportedLanguages[i].localeCode, localeCode.Trim(), StringComparison.OrdinalIgnoreCase))
                    return SupportedLanguages[i].localeCode;
            }

            return DefaultLocaleCode;
        }
    }
}
