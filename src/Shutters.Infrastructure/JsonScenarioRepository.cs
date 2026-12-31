using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the scenarios from a JSON text once, at construction.</summary>
    public class JsonScenarioRepository : IScenarioRepository
    {
        private const string EveryDevice = "*";

        private readonly IDeviceRepository _devices;
        private readonly Device[] _allDevices;
        private readonly DeviceIndex _index;
        private readonly IDeviceGroupRepository _groups;
        private readonly IStatusDisplay _display;
        private readonly Scenario[] _scenarios;

        public JsonScenarioRepository(
            IConfigurationSource source,
            IDeviceRepository devices,
            IDeviceGroupRepository groups,
            IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _devices = devices ?? throw new ArgumentNullException(nameof(devices));
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _allDevices = devices.GetAll();
            _index = DeviceIndex.Of(_allDevices);
            _scenarios = Load(source.ReadText());
        }

        public Scenario[] GetAll()
        {
            return (Scenario[])_scenarios.Clone();
        }

        public Scenario? FindByName(string name)
        {
            foreach (Scenario scenario in _scenarios)
            {
                if (scenario.Name == name)
                {
                    return scenario;
                }
            }

            return null;
        }

        private Scenario[] Load(string? text)
        {
            // These are optional: no file is not a mistake.
            if (text == null)
            {
                return [];
            }

            string? listError = ConfigurationText.TryReadList(text, "scenarios", out ArrayList? entries);

            if (entries == null)
            {
                _display.ShowMessage(LogLevel.Warning, nameof(JsonScenarioRepository), "Scénarios illisibles, aucun scénario chargé : " + listError + ".");
                return [];
            }

            Scenario[] scenarios = new Scenario[entries.Count];
            bool[] isNameTaken = ConfigurationText.FindDuplicatedNames(entries);
            int count = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                string? error = TryConvert(entries, i, isNameTaken, out Scenario? scenario);

                if (scenario == null)
                {
                    _display.ShowMessage(LogLevel.Warning, nameof(JsonScenarioRepository), "Scénario n° " + (i + 1).ToString() + " refusé : " + error + ".");
                    continue;
                }

                scenarios[count++] = scenario;
            }

            Scenario[] loaded = new Scenario[count];
            Array.Copy(scenarios, loaded, count);

            return loaded;
        }

        /// <summary>Returns the reason of the refusal, or null when the scenario is valid.</summary>
        private string? TryConvert(ArrayList entries, int index, bool[] isNameTaken, out Scenario? scenario)
        {
            scenario = null;

            if (entries[index] is not Hashtable fields)
            {
                return "ce n'est pas un objet JSON";
            }

            string? name = fields["name"] as string;
            string? error = ConfigurationText.FindNameError(name);

            if (error != null)
            {
                return error;
            }

            if (isNameTaken[index])
            {
                return "nom en double";
            }

            if (fields["actions"] is not ArrayList items || items.Count == 0)
            {
                return "la liste « actions » est absente ou vide";
            }

            ScenarioAction[] actions = new ScenarioAction[items.Count];

            for (int i = 0; i < actions.Length; i++)
            {
                error = TryConvertAction(items[i], out ScenarioAction? action);

                if (action == null)
                {
                    return "action n° " + (i + 1).ToString() + ", " + error;
                }

                actions[i] = action;
            }

            scenario = new Scenario(name!, actions);
            return null;
        }

        private string? TryConvertAction(object? item, out ScenarioAction? action)
        {
            action = null;

            if (item is not Hashtable fields)
            {
                return "ce n'est pas un objet JSON";
            }

            string? targetError = TryFindTargets(fields, out Device[]? targets);

            if (targetError != null)
            {
                return targetError;
            }

            if (!TryReadType(fields["do"] as string, out ScenarioActionType type))
            {
                return "action inconnue « " + fields["do"] + " »";
            }

            Position? position = null;
            MoveStep? step = null;

            if (type == ScenarioActionType.GoTo)
            {
                if (!ConfigurationText.TryReadWholeNumber(fields["position"], out int percent))
                {
                    return "position absente ou invalide, nombre entier attendu";
                }

                position = Position.FromRequest(percent);
            }
            else if (fields.Contains("position"))
            {
                return "position réservée à « goto »";
            }

            if (type == ScenarioActionType.Raise || type == ScenarioActionType.Lower)
            {
                if (!ConfigurationText.TryReadWholeNumber(fields["by"], out int percent) || percent < MoveStep.MinPercent)
                {
                    return "« by » absent ou invalide, nombre entier supérieur à 0 attendu";
                }

                step = new MoveStep(percent);
            }
            else if (fields.Contains("by"))
            {
                return "« by » réservé à « raise » et « lower »";
            }

            // For "*", with or without an exception, those without a favorite are skipped.
            if (type == ScenarioActionType.GoToFavorite && targets != null && !EveryDevice.Equals(fields["target"]))
            {
                foreach (Device device in targets)
                {
                    if (device.FavoritePosition == null)
                    {
                        return "« " + device.Name + " » n'a pas de position favorite";
                    }
                }
            }

            action = new ScenarioAction(type, targets, position, step);
            return null;
        }

        /// <summary>
        /// Returns the reason of the refusal, or null when the targets are found. Null targets mean every device.
        /// </summary>
        private string? TryFindTargets(Hashtable fields, out Device[]? targets)
        {
            targets = null;

            if (EveryDevice.Equals(fields["target"]) && !fields.Contains("except"))
            {
                return null;
            }

            bool[] isTarget = new bool[_allDevices.Length];
            string? error = Mark(isTarget, fields["target"], true, "cible inconnue", "target");

            if (error == null && fields.Contains("except"))
            {
                error = Mark(isTarget, fields["except"], false, "exception inconnue", "except");
            }

            if (error != null)
            {
                return error;
            }

            targets = GetMarked(_allDevices, isTarget);
            if (targets.Length > 0)
            {
                return null;
            }

            return fields.Contains("except") ? "l'exception ne laisse aucun appareil" : "aucun appareil à piloter";
        }

        /// <summary>
        /// Adds or removes the devices that one name or a list of names stands for. Returns the reason of the refusal,
        /// or null.
        /// </summary>
        private string? Mark(bool[] isTarget, object? names, bool value, string unknown, string field)
        {
            if (names is not ArrayList list)
            {
                list = [names];
            }

            if (list.Count == 0)
            {
                return "la liste « " + field + " » est vide";
            }

            foreach (object? name in list)
            {
                Device[]? named = FindDevices(name as string);

                if (named == null)
                {
                    return unknown + " « " + name + " »";
                }

                foreach (Device device in named)
                {
                    isTarget[_index.Find(device.Id)] = value;
                }
            }

            return null;
        }

        private Device[]? FindDevices(string? name)
        {
            if (name == null)
            {
                return null;
            }

            if (name == EveryDevice)
            {
                return _allDevices;
            }

            // Already reported with the devices: the other targets still have to move.
            if (_devices.IsIgnored(name))
            {
                return [];
            }

            Device? device = _devices.FindByName(name);
            return device != null ? [device] : _groups.FindByName(name)?.Devices;
        }

        private static Device[] GetMarked(Device[] devices, bool[] isTarget)
        {
            Device[] marked = new Device[devices.Length];
            int count = 0;

            for (int i = 0; i < devices.Length; i++)
            {
                if (isTarget[i])
                {
                    marked[count++] = devices[i];
                }
            }

            Device[] targets = new Device[count];
            Array.Copy(marked, targets, count);

            return targets;
        }

        private static bool TryReadType(string? text, out ScenarioActionType type)
        {
            type = ScenarioActionType.Open;

            switch (text)
            {
                case "open":
                    return true;
                case "close":
                    type = ScenarioActionType.Close;
                    return true;
                case "goto":
                    type = ScenarioActionType.GoTo;
                    return true;
                case "favorite":
                    type = ScenarioActionType.GoToFavorite;
                    return true;
                case "raise":
                    type = ScenarioActionType.Raise;
                    return true;
                case "lower":
                    type = ScenarioActionType.Lower;
                    return true;
                default:
                    return false;
            }
        }
    }
}
