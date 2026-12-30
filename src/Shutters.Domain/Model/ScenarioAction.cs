using System;

namespace Shutters.Domain.Model
{
    public sealed class ScenarioAction
    {
        /// <param name="targets">Null means every shutter.</param>
        public ScenarioAction(
            ScenarioActionType type,
            Shutter[]? targets = null,
            Position? position = null,
            MoveStep? step = null)
        {
            if ((type == ScenarioActionType.GoTo) != (position != null))
            {
                throw new ArgumentException("Une position est attendue pour « goto », et pour elle seule.");
            }

            if ((type == ScenarioActionType.Raise || type == ScenarioActionType.Lower) != (step != null))
            {
                throw new ArgumentException("Un pas est attendu pour « raise » et « lower », et pour eux seuls.");
            }

            Type = type;
            Targets = targets;
            Position = position;
            Step = step;
        }

        public ScenarioActionType Type { get; }

        public Shutter[]? Targets { get; }

        public Position? Position { get; }

        public MoveStep? Step { get; }

        public bool AppliesTo(Shutter shutter)
        {
            if (Type == ScenarioActionType.GoToFavorite && shutter.FavoritePosition == null)
            {
                return false;
            }

            if (Targets == null)
            {
                return true;
            }

            foreach (Shutter target in Targets)
            {
                if (target.Id.Equals(shutter.Id))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
