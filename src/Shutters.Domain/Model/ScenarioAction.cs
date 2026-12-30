using System;

namespace Shutters.Domain.Model
{
    public sealed class ScenarioAction
    {
        /// <param name="targets">Null means every shutter.</param>
        public ScenarioAction(ScenarioActionType type, Shutter[]? targets = null, Position? position = null)
        {
            if ((type == ScenarioActionType.GoTo) != (position != null))
            {
                throw new ArgumentException("Une position est attendue pour « goto », et pour elle seule.");
            }

            Type = type;
            Targets = targets;
            Position = position;
        }

        public ScenarioActionType Type { get; }

        public Shutter[]? Targets { get; }

        public Position? Position { get; }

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
