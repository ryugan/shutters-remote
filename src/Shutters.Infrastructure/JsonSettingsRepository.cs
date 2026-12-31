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
                _display.ShowMessage(LogLevel.Warning, nameof(JsonSettingsRepository), ConfigurationText.DescribeDefaults("settings.json", "en, Europe/Paris, sans position", error!));
                return new Settings(Language.English, HouseTimeZone.Paris);
            }

            return new Settings(ReadLanguage(root), ReadTimeZone(root), ReadLocation(root));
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
                        LogLevel.Warning, nameof(JsonSettingsRepository),
                        ConfigurationText.DescribeDefault("language (« " + root["language"] + " »)", "en", "fr ou en"));
                    return Language.English;
            }
        }

        private Location? ReadLocation(Hashtable root)
        {
            if (!root.Contains("location"))
            {
                return null;
            }

            if (root["location"] is Hashtable fields
                && ConfigurationText.TryReadNumber(fields["latitude"], out double latitude)
                && ConfigurationText.TryReadNumber(fields["longitude"], out double longitude)
                && Location.IsValid(latitude, longitude))
            {
                return new Location(latitude, longitude);
            }

            // The values are private: they are not shown.
            _display.ShowMessage(
                LogLevel.Warning, nameof(JsonSettingsRepository),
                ConfigurationText.DescribeDefault("location", "sans position", "latitude de -90 à 90 et longitude de -180 à 180"));
            return null;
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
                    LogLevel.Warning, nameof(JsonSettingsRepository),
                    ConfigurationText.DescribeDefault("timeZone (« " + root["timeZone"] + " »)", "Europe/Paris", "Europe/Paris, Europe/London ou UTC"));
            }

            return zone ?? HouseTimeZone.Paris;
        }
    }
}
