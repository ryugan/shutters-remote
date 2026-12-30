using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>Loads the scenarios from a JSON text once, at construction.</summary>
    public class JsonScenarioRepository : IScenarioRepository
    {
        private const string EveryShutter = "*";

        private readonly IShutterRepository _shutters;
        private readonly IShutterGroupRepository _groups;
        private readonly IStatusDisplay _display;
        private readonly Scenario[] _scenarios;

        public JsonScenarioRepository(
            IConfigurationSource source,
            IShutterRepository shutters,
            IShutterGroupRepository groups,
            IStatusDisplay display)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            _shutters = shutters ?? throw new ArgumentNullException(nameof(shutters));
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));
            _display = display ?? throw new ArgumentNullException(nameof(display));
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
                return new Scenario[0];
            }

            string? listError = ConfigurationText.TryReadList(text, "scenarios", out ArrayList? entries);

            if (entries == null)
            {
                _display.ShowMessage("Scénarios illisibles, aucun scénario chargé : " + listError + ".");
                return new Scenario[0];
            }

            Scenario[] scenarios = new Scenario[entries.Count];
            int count = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                string? error = TryConvert(entries, i, out Scenario? scenario);

                if (scenario == null)
                {
                    _display.ShowMessage("Scénario n° " + (i + 1).ToString() + " refusé : " + error + ".");
                    continue;
                }

                scenarios[count++] = scenario;
            }

            Scenario[] loaded = new Scenario[count];
            Array.Copy(scenarios, loaded, count);

            return loaded;
        }

        /// <summary>Returns the reason of the refusal, or null when the scenario is valid.</summary>
        private string? TryConvert(ArrayList entries, int index, out Scenario? scenario)
        {
            scenario = null;

            if (!(entries[index] is Hashtable fields))
            {
                return "ce n'est pas un objet JSON";
            }

            string? name = fields["name"] as string;
            string? error = ConfigurationText.FindNameError(name);

            if (error != null)
            {
                return error;
            }

            if (ConfigurationText.IsNameDuplicated(entries, index))
            {
                return "nom en double";
            }

            if (!(fields["actions"] is ArrayList items) || items.Count == 0)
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

            if (!(item is Hashtable fields))
            {
                return "ce n'est pas un objet JSON";
            }

            if (!TryFindTargets(fields["target"] as string, out Shutter[]? targets))
            {
                return "cible inconnue « " + fields["target"] + " »";
            }

            if (!TryReadType(fields["do"] as string, out ScenarioActionType type))
            {
                return "action inconnue « " + fields["do"] + " »";
            }

            Position? position = null;
            MoveStep? step = null;

            if (type == ScenarioActionType.GoTo)
            {
                if (!(fields["position"] is int percent) || percent < Position.MinPercent || percent > Position.MaxPercent)
                {
                    return "position absente ou invalide, nombre entier de 0 à 100 attendu";
                }

                position = new Position(percent);
            }
            else if (fields.Contains("position"))
            {
                return "position réservée à « goto »";
            }

            if (type == ScenarioActionType.Raise || type == ScenarioActionType.Lower)
            {
                if (!(fields["by"] is int percent) || percent < MoveStep.MinPercent || percent > MoveStep.MaxPercent)
                {
                    return "« by » absent ou invalide, nombre entier de 1 à 100 attendu";
                }

                step = new MoveStep(percent);
            }
            else if (fields.Contains("by"))
            {
                return "« by » réservé à « raise » et « lower »";
            }

            if (type == ScenarioActionType.GoToFavorite && targets != null)
            {
                foreach (Shutter shutter in targets)
                {
                    if (shutter.FavoritePosition == null)
                    {
                        return "« " + shutter.Name + " » n'a pas de position favorite";
                    }
                }
            }

            action = new ScenarioAction(type, targets, position, step);
            return null;
        }

        /// <summary>Null targets mean every shutter.</summary>
        private bool TryFindTargets(string? name, out Shutter[]? targets)
        {
            targets = null;

            if (name == null || name == EveryShutter)
            {
                return name != null;
            }

            Shutter? shutter = _shutters.FindByName(name);
            targets = shutter != null ? new Shutter[] { shutter } : _groups.FindByName(name)?.Shutters;

            return targets != null;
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
