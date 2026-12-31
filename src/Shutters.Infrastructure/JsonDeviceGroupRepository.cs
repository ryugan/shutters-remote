using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the groups from a JSON text once, at construction.</summary>
    public class JsonDeviceGroupRepository : IDeviceGroupRepository
    {
        private readonly IDeviceRepository _devices;
        private readonly IStatusDisplay _display;
        private readonly DeviceIndex _index;

        // Used as a set: the names of the devices, normalized.
        private readonly Hashtable _deviceNames = [];
        private readonly DeviceGroup[] _groups;

        public JsonDeviceGroupRepository(IConfigurationSource source, IDeviceRepository devices, IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _devices = devices ?? throw new ArgumentNullException(nameof(devices));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            Device[] all = devices.GetAll();
            _index = DeviceIndex.Of(all);

            foreach (Device device in all)
            {
                _deviceNames[ConfigurationText.Normalize(device.Name)] = true;
            }

            _groups = Load(source.ReadText());
        }

        public DeviceGroup[] GetAll()
        {
            return (DeviceGroup[])_groups.Clone();
        }

        public DeviceGroup? FindByName(string name)
        {
            foreach (DeviceGroup group in _groups)
            {
                if (group.Name == name)
                {
                    return group;
                }
            }

            return null;
        }

        private DeviceGroup[] Load(string? text)
        {
            // These are optional: no file is not a mistake.
            if (text == null)
            {
                return [];
            }

            string? listError = ConfigurationText.TryReadList(text, "groups", out ArrayList? entries);

            if (entries == null)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceGroupRepository), "Groupes illisibles, aucun groupe chargé : " + listError + ".");
                return [];
            }

            DeviceGroup[] groups = new DeviceGroup[entries.Count];
            bool[] isNameTaken = ConfigurationText.FindDuplicatedNames(entries);
            int count = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                string? error = TryConvert(entries, i, isNameTaken, out DeviceGroup? group);

                if (group == null)
                {
                    _display.ShowMessage(LogLevel.Warning, nameof(JsonDeviceGroupRepository), "Groupe n° " + (i + 1).ToString() + " refusé : " + error + ".");
                    continue;
                }

                groups[count++] = group;
            }

            DeviceGroup[] loaded = new DeviceGroup[count];
            Array.Copy(groups, loaded, count);

            return loaded;
        }

        /// <summary>Returns the reason of the refusal, or null when the group is valid.</summary>
        private string? TryConvert(ArrayList entries, int index, bool[] isNameTaken, out DeviceGroup? group)
        {
            group = null;

            if (entries[index] is not Hashtable fields)
            {
                return "ce n'est pas un objet JSON";
            }

            string? name = fields["name"] as string;
            string? error = ConfigurationText.FindNameError(name) ?? FindConflict(name!);

            if (error != null)
            {
                return error;
            }

            if (isNameTaken[index])
            {
                return "nom en double";
            }

            if (fields["devices"] is not ArrayList names || names.Count == 0)
            {
                return "la liste « devices » est absente ou vide";
            }

            Device[] members = new Device[names.Count];
            bool[] isMember = new bool[_index.Count];
            int count = 0;

            for (int i = 0; i < names.Count; i++)
            {
                // Already reported with the devices: the others of the group still have to move.
                if (names[i] is string text && _devices.IsIgnored(text))
                {
                    continue;
                }

                Device? device = names[i] is string deviceName ? _devices.FindByName(deviceName) : null;

                if (device == null)
                {
                    return "appareil inconnu « " + names[i] + " »";
                }

                int place = _index.Find(device.Id);

                if (isMember[place])
                {
                    return "appareil cité deux fois « " + device.Name + " »";
                }

                isMember[place] = true;
                members[count++] = device;
            }

            if (count == 0)
            {
                return "aucun de ses appareils n'est utilisable";
            }

            Device[] kept = new Device[count];
            Array.Copy(members, kept, count);
            group = new DeviceGroup(name!, kept);
            return null;
        }

        private string? FindConflict(string name)
        {
            if (name.Trim() == "*")
            {
                return "« * » est réservé";
            }

            return _deviceNames.Contains(ConfigurationText.Normalize(name)) ? "ce nom est déjà celui d'un appareil" : null;
        }
    }
}
