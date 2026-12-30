using System;

namespace Shutters.Domain.Model
{
    public sealed class ShutterState
    {
        private readonly Position? _position;

        private ShutterState(Position? position, ShutterMovement movement)
        {
            _position = position;
            Movement = movement;
        }

        public bool HasKnownPosition => _position != null;

        public Position Position => _position ?? throw new InvalidOperationException("La position du volet est inconnue.");

        public ShutterMovement Movement { get; }

        public static ShutterState At(Position position, ShutterMovement movement)
        {
            if (position == null)
            {
                throw new ArgumentNullException(nameof(position));
            }

            return new ShutterState(position, movement);
        }

        public static ShutterState WithUnknownPosition(ShutterMovement movement)
        {
            return new ShutterState(null, movement);
        }
    }
}
