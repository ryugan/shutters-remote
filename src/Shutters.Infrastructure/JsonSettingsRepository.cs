using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the general settings from a JSON text once, at construction. English and Paris by default.</summary>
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
            _settings = Load(source.ReadText());
        }

        public Settings Get()
        {
            return _settings;
        }

        private Settings Load(string? text)
        {
            if (text == null)
            {
                return new Settings(Language.English, HouseTimeZone.Paris);
            }

            string? error = ConfigurationText.TryParse(text, out Hashtable? root);

            if (root == null)
            {
                _display.ShowMessage("Réglages illisibles, anglais et Europe/Paris utilisés : " + error + ".");
                return new Settings(Language.English, HouseTimeZone.Paris);
            }

            return new Settings(ReadLanguage(root), ReadTimeZone(root));
        }

        private Language ReadLanguage(Hashtable root)
        {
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

        private HouseTimeZone ReadTimeZone(Hashtable root)
        {
            if (!root.Contains("timeZone"))
            {
                return HouseTimeZone.Paris;
            }

            HouseTimeZone? zone = HouseTimeZone.FindByName(root["timeZone"] as string);

            if (zone == null)
            {
                _display.ShowMessage(
                    "Fuseau inconnu « " + root["timeZone"]
                    + " », Europe/Paris utilisé. Fuseaux possibles : Europe/Paris, Europe/London, UTC.");
            }

            return zone ?? HouseTimeZone.Paris;
        }
    }
}
