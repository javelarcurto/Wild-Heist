using System;
using UnityEngine.Localization.Settings;

namespace WildHeist.Localization
{
    public static class LocalizationHelper
    {
        public const string UIGeneralTable = "UI_General";

        public static string GetUI(string key, string fallback = null)
        {
            return Get(UIGeneralTable, key, fallback);
        }

        public static string FormatUI(string key, string fallbackFormat, params object[] args)
        {
            return Format(UIGeneralTable, key, fallbackFormat, args);
        }

        public static string Format(string tableName, string key, string fallbackFormat, params object[] args)
        {
            string template = Get(tableName, key, fallbackFormat);
            if (args == null || args.Length == 0 || string.IsNullOrEmpty(template))
                return template;

            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return fallbackFormat != null ? string.Format(fallbackFormat, args) : template;
            }
        }

        public static string Get(string tableName, string key, string fallback = null)
        {
            if (string.IsNullOrEmpty(tableName) || string.IsNullOrEmpty(key))
                return fallback ?? string.Empty;

            if (!LocalizationSettings.InitializationOperation.IsDone)
                return fallback ?? key;

            string result = LocalizationSettings.StringDatabase.GetLocalizedString(tableName, key);
            if (string.IsNullOrEmpty(result) || result.StartsWith("No translation found", StringComparison.Ordinal))
                return fallback ?? key;

            return result;
        }

        public static string GetCharacterName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return string.Empty;

            string upper = rawName.Trim().ToUpperInvariant();
            switch (upper)
            {
                case "JAGUAR":
                case "ON\u00C7A":
                case "ONCA":
                    return GetUI("CHAR_JAGUAR", "JAGUAR");
                case "ANTEATER":
                case "TAMANDU\u00C1":
                case "TAMANDUA":
                    return GetUI("CHAR_ANTEATER", "ANTEATER");
                case "PARROT":
                case "PAPAGAIO":
                    return GetUI("CHAR_PARROT", "PARROT");
                case "OPOSSUM":
                case "CU\u00CDCA":
                case "CUICA":
                    return GetUI("CHAR_OPOSSUM", "OPOSSUM");
                default:
                    return upper;
            }
        }
    }
}