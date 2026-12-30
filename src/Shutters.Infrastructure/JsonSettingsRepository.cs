using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the general settings from a JSON text once, at construction. English by default.</summary>
    public class JsonSettingsRepository : ISettingsRepository
    {
        private readonly IStatusDisplay _display;
        private readonly Settings _settings;

        public JsonSettingsRepository(IConfigurationSource source, IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _display = display ?? throw new ArgumentNullException(nameof(display));
            _settings = new Settings(LoadLanguage(source.ReadText()));
        }

        public Settings Get()
        {
            return _settings;
        }

        private Language LoadLanguage(string? text)
        {
            if (text == null)
            {
                return Language.English;
            }

            string? error = ConfigurationText.TryParse(text, out Hashtable? root);

            if (root == null)
            {
                _display.ShowMessage("Réglages illisibles, anglais utilisé : " + error + ".");
                return Language.English;
            }

            if (!root.Contains("language"))
            {
                return Language.English;
            }

            switch (root["language"] as string)
            {
                case "fr":
                    return Language.French;
                case "en":
                    return Language.English;
                default:
                    _display.ShowMessage(
                        "Langue inconnue « " + root["language"] + " », anglais utilisé. Langues possibles : fr, en.");
                    return Language.English;
            }
        }
    }
}
