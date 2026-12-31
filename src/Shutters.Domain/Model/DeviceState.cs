using System;

namespace Shutters.Domain.Model
{
    public sealed class DeviceState
    {
        private readonly Position? _position;

        private DeviceState(Position? position, DeviceMovement movement)
        {
            _position = position;
            Movement = movement;
        }

        public bool HasKnownPosition => _position != null;

        public Position Position => _position ?? throw new InvalidOperationException("La position de l'appareil est inconnue.");

        public DeviceMovement Movement { get; }

        public static DeviceState At(Position position, DeviceMovement movement)
        {
            if (position == null)
            {
                throw new ArgumentNullException(nameof(position));
            }

            return new DeviceState(position, movement);
        }

        public static DeviceState WithUnknownPosition(DeviceMovement movement)
        {
            return new DeviceState(null, movement);
        }
    }
}
