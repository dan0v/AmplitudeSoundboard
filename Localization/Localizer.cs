/*
    AmplitudeSoundboard
    Copyright (C) 2021-2026 dan0v
    https://git.dan0v.com/AmplitudeSoundboard

    This file is part of AmplitudeSoundboard.

    AmplitudeSoundboard is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    AmplitudeSoundboard is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with AmplitudeSoundboard.  If not, see <https://www.gnu.org/licenses/>.
*/

using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Resources;

namespace Amplitude.Localization
{
    class Localizer : INotifyPropertyChanged
    {
        public static readonly Dictionary<string, string> Languages = new Dictionary<string, string>
        {
            { "English", "en" },
            { "Español", "es" },
            { "Français", "fr" },
            { "Italiano", "it" },
            { "Magyar", "hu" },
            { "Nederlands", "nl" },
            { "Polski", "pl" },
            { "Pусский", "ru" },
            { "简体中文", "zh-Hans" },
        };

        private static Dictionary<string, string> inverseLanguages => Languages.ToDictionary(l => l.Value, l => l.Key);

        public const string FALLBACK_LANGUAGE = "English";

        private const string IndexerName = "Item";
        private const string IndexerArrayName = "Item[]";
        private ResourceManager? resources;

        private Localizer()
        {
            LoadLanguage();
        }

        public void LoadLanguage()
        {
            resources = new ResourceManager(typeof(Language));
            Invalidate();
        }

        public void ChangeLanguage(string language)
        {
            if (string.IsNullOrEmpty(language) || !Languages.ContainsKey(language))
            {
                language = FALLBACK_LANGUAGE;
            }

            CultureInfo.CurrentUICulture = new CultureInfo(Languages[language]);
            LoadLanguage();
        }

        public string TryUseSystemLanguageFallbackEnglish()
        {
            string curLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (inverseLanguages.TryGetValue(curLang, out string? fullLang))
            {
                ChangeLanguage(fullLang);
                return fullLang;
            }

            // Some languages use script/region qualified culture codes (for example
            // "zh-Hans"), which the two-letter lookup above cannot match. Walk up the
            // culture chain so those system languages are still detected.
            //
            // The walk is bounded twice over: (a) the chain is short and finite,
            // e.g. zh-CN -> zh-CHS -> zh-Hans -> zh -> InvariantCulture, where
            // CultureInfo.Name is the empty string and so ends the loop; and (b) an
            // explicit depth limit guarantees exit even if a platform ever reports an
            // unexpected parent chain. Note CultureInfo.Name is never null and
            // CultureInfo.Parent is never null either (the root culture is its own
            // parent), so a null check on Parent would spin forever.
            CultureInfo culture = CultureInfo.CurrentUICulture;
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(culture.Name); depth++)
            {
                if (inverseLanguages.TryGetValue(culture.Name, out string? qualifiedLang))
                {
                    ChangeLanguage(qualifiedLang);
                    return qualifiedLang;
                }

                culture = culture.Parent;
            }

            ChangeLanguage(FALLBACK_LANGUAGE);
            return FALLBACK_LANGUAGE;
        }

        public string this[string key]
        {
            get
            {
                string? ret = resources?.GetString(key)?.Replace(@"\\n", "\n");
                if (string.IsNullOrEmpty(ret))
                {
                    ret = $"Localize:{key}";
                }
                return ret;
            }
        }

        public static Localizer Instance { get; set; } = new Localizer();
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Invalidate()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(IndexerName));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(IndexerArrayName));
        }
    }
}
