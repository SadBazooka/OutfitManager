using System;
using System.Collections.Generic;
using System.IO;
using EFT;
using Newtonsoft.Json;

namespace OutfitManager
{
    internal static class Strings
    {
        static string loadedCulture;
        static Dictionary<string, string> translations;

        internal static string Get(string english)
        {
            var culture = LocalizationManager.Instance?.Culture ?? "en";
            if (!string.Equals(loadedCulture, culture, StringComparison.OrdinalIgnoreCase))
            {
                var resource = "OutfitManager.locales." + culture.ToLowerInvariant() + ".json";
                using var stream = typeof(Strings).Assembly.GetManifestResourceStream(resource);
                using var reader = stream == null ? null : new StreamReader(stream);
                translations = reader == null ? null :
                    JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
                loadedCulture = culture;
            }
            return translations != null && translations.TryGetValue(english, out var value) ? value : english;
        }

        internal static string Format(string english, object value) => string.Format(Get(english), value);

        internal static string Game(string key, string fallback)
        {
            var text = key.Localized();
            return string.IsNullOrWhiteSpace(text) || text == key ? fallback : text;
        }
    }
}
