using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Loads the technical settings from a JSON text once, at construction. The file is optional, and also holds what
    /// only the emulated chip needs.
    /// </summary>
    public class JsonTechnicalSettingsRepository : ITechnicalSettingsRepository
    {
        private readonly IStatusDisplay _display;
        private readonly TechnicalSettings _settings;

        public JsonTechnicalSettingsRepository(IConfigurationSource source, IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _display = display ?? throw new ArgumentNullException(nameof(display));
            _settings = Load(source.ReadText());
        }

        public TechnicalSettings Get()
        {
            return _settings;
        }

        private TechnicalSettings Load(string? text)
        {
            if (text == null)
            {
                return new TechnicalSettings();
            }

            string? error = ConfigurationText.TryParse(text, out Hashtable? root);

            if (root == null)
            {
                Warn(ConfigurationText.DescribeDefaults(
                    "technical.json",
                    "maxDevices " + TechnicalSettings.DefaultMaxDevices.ToString() + ", sendingMode " + GetName(TechnicalSettings.DefaultSendingMode) + ", debug false",
                    error!));
                return new TechnicalSettings();
            }

            return new TechnicalSettings(
                ReadMaxDevices(root),
                ReadBoolean(root, "debug"),
                ReadSendingMode(root));
        }

        private int ReadMaxDevices(Hashtable root)
        {
            object? value = root["maxDevices"];

            if (value == null)
            {
                return TechnicalSettings.DefaultMaxDevices;
            }

            if (value as string == "*")
            {
                return TechnicalSettings.Unlimited;
            }

            if (ConfigurationText.TryReadWholeNumber(value, out int maxDevices) && maxDevices >= 1)
            {
                return maxDevices;
            }

            Warn(ConfigurationText.DescribeDefault(
                "maxDevices (« " + value + " »)", TechnicalSettings.DefaultMaxDevices.ToString(), "nombre entier à partir de 1 ou \"*\""));
            return TechnicalSettings.DefaultMaxDevices;
        }

        private SendingMode ReadSendingMode(Hashtable root)
        {
            if (!root.Contains("sendingMode"))
            {
                return TechnicalSettings.DefaultSendingMode;
            }

            switch (root["sendingMode"] as string)
            {
                case "oneByOne":
                    return SendingMode.OneByOne;
                case "severalAtOnce":
                    return SendingMode.SeveralAtOnce;
                case "group":
                    return SendingMode.Group;
                default:
                    Warn(ConfigurationText.DescribeDefault(
                        "sendingMode (« " + root["sendingMode"] + " »)",
                        GetName(TechnicalSettings.DefaultSendingMode),
                        "oneByOne, severalAtOnce ou group"));
                    return SendingMode.Unknown;
            }
        }

        /// <summary>As written in the file.</summary>
        private static string GetName(SendingMode mode)
        {
            return mode == SendingMode.SeveralAtOnce ? "severalAtOnce" : mode == SendingMode.Group ? "group" : "oneByOne";
        }

        private bool ReadBoolean(Hashtable root, string name)
        {
            if (!root.Contains(name))
            {
                return false;
            }

            if (root[name] is bool value)
            {
                return value;
            }

            Warn(ConfigurationText.DescribeDefault(name + " (« " + root[name] + " »)", "false", "true ou false"));
            return false;
        }

        private void Warn(string message)
        {
            _display.ShowMessage(LogLevel.Warning, nameof(JsonTechnicalSettingsRepository), message);
        }
    }
}
