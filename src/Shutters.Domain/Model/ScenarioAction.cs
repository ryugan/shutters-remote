using System;

namespace Shutters.Domain.Model
{
    public sealed class ScenarioAction
    {
        /// <param name="targets">Null means every device.</param>
        public ScenarioAction(
            ScenarioActionType type,
            Device[]? targets = null,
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
            Order = CreateOrder(type, position, step);
        }

        public ScenarioActionType Type { get; }

        public Device[]? Targets { get; }

        public Position? Position { get; }

        public MoveStep? Step { get; }

        /// <summary>One instance for all the targets, so that they can receive it together.</summary>
        public DeviceOrder Order { get; }

        /// <summary>False when a device has no favorite position to go to.</summary>
        public bool CanMove(Device device)
        {
            return Type != ScenarioActionType.GoToFavorite || device.FavoritePosition != null;
        }

        private static DeviceOrder CreateOrder(ScenarioActionType type, Position? position, MoveStep? step)
        {
            switch (type)
            {
                case ScenarioActionType.Open:
                    return DeviceOrder.Open;
                case ScenarioActionType.Close:
                    return DeviceOrder.Close;
                case ScenarioActionType.GoTo:
                    return DeviceOrder.GoTo(position!);
                case ScenarioActionType.Raise:
                    return DeviceOrder.Raise(step!);
                case ScenarioActionType.Lower:
                    return DeviceOrder.Lower(step!);
                default:
                    return DeviceOrder.GoToFavorite;
            }
        }
    }
}
