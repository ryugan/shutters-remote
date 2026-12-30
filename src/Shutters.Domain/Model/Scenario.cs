using System;

namespace Shutters.Domain.Model
{
    /// <summary>A named list of actions, all sent at once.</summary>
    public sealed class Scenario
    {
        public Scenario(string name, ScenarioAction[] actions)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom du scénario est vide.");
            }

            if (actions == null || actions.Length == 0)
            {
                throw new ArgumentException("Le scénario n'a aucune action.");
            }

            Name = name;
            Actions = actions;
        }

        public string Name { get; }

        public ScenarioAction[] Actions { get; }
    }
}
