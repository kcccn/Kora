using System;
using System.Globalization;

namespace Kora
{
    internal static class Strings
    {
        private static volatile string _currentLanguage = "auto";

        public static string CurrentLanguage
        {
            get { return _currentLanguage; }
            private set { _currentLanguage = value; }
        }

        public static bool IsEnglish
        {
            get
            {
                string lang = _currentLanguage;
                if (string.Equals(lang, "en-US", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                if (string.Equals(lang, "zh-CN", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                CultureInfo ui = CultureInfo.CurrentUICulture;
                string name = ui != null ? ui.Name : null;
                if (string.IsNullOrEmpty(name))
                {
                    return true;
                }
                return !name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string NormalizeLanguage(string lang)
        {
            if (string.IsNullOrWhiteSpace(lang))
            {
                return "auto";
            }

            string trimmed = lang.Trim();
            if (string.Equals(trimmed, "auto", StringComparison.OrdinalIgnoreCase))
            {
                return "auto";
            }
            if (string.Equals(trimmed, "en", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "en-US", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "en_US", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("en-", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("en_", StringComparison.OrdinalIgnoreCase))
            {
                return "en-US";
            }
            if (string.Equals(trimmed, "zh", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "zh-CN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "zh_CN", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("zh-", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("zh_", StringComparison.OrdinalIgnoreCase))
            {
                return "zh-CN";
            }

            return "auto";
        }

        public static void SetLanguage(string lang)
        {
            CurrentLanguage = NormalizeLanguage(lang);
        }

        public static string T(string zh, string en)
        {
            return IsEnglish ? en : zh;
        }
    }
}
