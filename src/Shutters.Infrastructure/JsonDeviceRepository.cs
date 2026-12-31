using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure.Dto;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the devices from a JSON text once, at construction.</summary>
    public class JsonDeviceRepository : IDeviceRepository
    {
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly InMemoryDeviceRepository _devices;
        private readonly int _maxDevices;

        // Names left out: one too many, or an unknown type.
        private readonly ArrayList _ignored = [];

        /// <param name="maxDevices">The next ones are ignored.</param>
        public JsonDeviceRepository(
            IConfigurationSource source,
            IStatusDisplay display,
            IErrorLog errors,
            int maxDevices)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _display = display ?? throw new ArgumentNullException(nameof(display));
            _errors = errors ?? throw new ArgumentNullException(nameof(errors));
            _maxDevices = maxDevices;
            _devices = new InMemoryDeviceRepository(Load(source.ReadText()));
        }

        public Device[] GetAll()
        {
            return _devices.GetAll();
        }

        public Device? FindById(DeviceId id)
        {
            return _devices.FindById(id);
        }

        public Device? FindByName(string name)
        {
            return _devices.FindByName(name);
        }

        public bool IsIgnored(string name)
        {
            foreach (string ignored in _ignored)
            {
                if (ignored == name)
                {
                    return true;
                }
            }

            return false;
        }

        private Device[] Load(string? text)
        {
            if (text == null)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceRepository), "Configuration absente : aucun appareil chargé.");
                return [];
            }

            string? error = ConfigurationText.TryReadList(text, "devices", out ArrayList? entries);

            if (entries == null)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceRepository), "Configuration illisible, aucun appareil chargé : " + error + ".");
                return [];
            }

            return LoadEntries(entries);
        }

        private Device[] LoadEntries(ArrayList entries)
        {
            Device?[] devices = new Device?[entries.Count];

            for (int i = 0; i < devices.Length; i++)
            {
                string? error = TryConvert(entries[i], out devices[i], out string? ignored);

                if (ignored != null)
                {
                    _ignored.Add(ignored);
                    ReportIgnored("Appareil n° " + (i + 1).ToString() + " refusé : " + error + ".");
                }
                else if (error != null)
                {
                    _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceRepository), "Appareil n° " + (i + 1).ToString() + " refusé : " + error + ".");
                }
            }

            string[] addresses = new string[devices.Length];
            string[] names = new string[devices.Length];

            for (int i = 0; i < devices.Length; i++)
            {
                addresses[i] = devices[i]?.Id.Digits ?? "";
                names[i] = ConfigurationText.Normalize(devices[i]?.Name ?? "");
            }

            bool[] isAddressTaken = ConfigurationText.FindDuplicates(addresses);
            bool[] isNameTaken = ConfigurationText.FindDuplicates(names);
            Device[] unique = new Device[devices.Length];
            int count = 0;

            for (int i = 0; i < devices.Length; i++)
            {
                Device? device = devices[i];

                if (device == null)
                {
                    continue;
                }

                if (isAddressTaken[i] || isNameTaken[i])
                {
                    string error = isAddressTaken[i] ? "adresse en double" : "nom en double";
                    _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceRepository), "Appareil n° " + (i + 1).ToString() + " « " + device.Name + " » refusé : " + error + ".");
                    continue;
                }

                unique[count++] = device;
            }

            Device[] loaded = new Device[count > _maxDevices ? _maxDevices : count];
            Array.Copy(unique, loaded, loaded.Length);

            if (count > _maxDevices)
            {
                IgnoreFrom(unique, _maxDevices, count);
            }

            return loaded;
        }

        private void IgnoreFrom(Device[] devices, int start, int count)
        {
            string names = "";

            for (int i = start; i < count; i++)
            {
                _ignored.Add(devices[i].Name);
                names += (names.Length == 0 ? "" : ", ") + "« " + devices[i].Name + " »";
            }

            ReportIgnored("Trop d'appareils : " + _maxDevices.ToString() + " au maximum. Appareils ignorés : " + names + ".");
        }

        /// <summary>Kept in the log too: a device that obeys nobody is noticed long after the start.</summary>
        private void ReportIgnored(string message)
        {
            _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceRepository), message);
            _errors.Record(nameof(JsonDeviceRepository), new InvalidOperationException(message));
        }

        /// <summary>Returns the reason of the refusal, or null when the device is valid.</summary>
        /// <param name="ignored">Name of a device whose type is unknown. Null in any other case.</param>
        private static string? TryConvert(object? item, out Device? device, out string? ignored)
        {
            device = null;
            ignored = null;

            if (item is not Hashtable fields)
            {
                return "ce n'est pas un objet JSON";
            }

            DeviceEntryDto entry = new(fields);

            if (!DeviceId.TryParse(entry.Address, out DeviceId? id))
            {
                return "adresse invalide, attendu 0x suivi de 16 chiffres hexadécimaux non tous nuls, entre guillemets";
            }

            string? nameError = ConfigurationText.FindNameError(entry.Name);

            if (nameError != null)
            {
                return nameError;
            }

            if (entry.HasDescription && entry.Description is not string)
            {
                return "description invalide, texte attendu";
            }

            Position? favoritePosition = null;

            if (entry.HasFavoritePosition)
            {
                if (!ConfigurationText.TryReadWholeNumber(entry.FavoritePosition, out int percent))
                {
                    return "favoritePosition invalide, nombre entier attendu";
                }

                favoritePosition = Position.FromRequest(percent);
            }

            // The first files had no type: they only held shutters.
            device = Create(entry.HasType ? entry.Type as string : "shutter", id!, entry, favoritePosition);

            if (device == null)
            {
                ignored = entry.Name;
                return "type inconnu « " + entry.Type + " », types possibles : shutter, light";
            }

            return null;
        }

        /// <summary>The only place that turns a type of the file into a class. Null when this version does not know it.</summary>
        private static Device? Create(string? type, DeviceId id, DeviceEntryDto entry, Position? favoritePosition)
        {
            string description = entry.Description as string ?? "";

            switch (type)
            {
                case "shutter":
                    return new Shutter(id, entry.Name!, description, favoritePosition);
                case "light":
                    return new Light(id, entry.Name!, description, favoritePosition);
                default:
                    return null;
            }
        }
    }
}
