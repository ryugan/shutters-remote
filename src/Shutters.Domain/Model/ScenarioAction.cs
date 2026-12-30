using System;

namespace Shutters.Domain.Model
{
    public sealed class ScenarioAction
    {
        /// <param name="target">Null means every shutter.</param>
        public ScenarioAction(ScenarioActionType type, ShutterId? target = null, Position? position = null)
        {
            if ((type == ScenarioActionType.GoTo) != (position != null))
            {
                throw new ArgumentException("Une position est attendue pour « goto », et pour elle seule.");
            }

            Type = type;
            Target = target;
            Position = position;
        }

        public ScenarioActionType Type { get; }

        public ShutterId? Target { get; }

        public Position? Position { get; }

        public bool AppliesTo(Shutter shutter)
        {
            if (Type == ScenarioActionType.GoToFavorite && shutter.FavoritePosition == null)
            {
                return false;
            }

            return Target == null || Target.Equals(shutter.Id);
        }
    }
}
