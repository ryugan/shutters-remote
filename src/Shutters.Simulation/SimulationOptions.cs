using System;
using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    public sealed class SimulationOptions
    {
        /// <summary>Simulation value, not measured on a real shutter.</summary>
        public static readonly TimeSpan DefaultFullTravelTime = TimeSpan.FromSeconds(20);

        public SimulationOptions(ShutterId[] shutterIds, Position initialPosition, TimeSpan fullTravelTime)
        {
            if (fullTravelTime.Ticks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fullTravelTime));
            }

            ShutterIds = shutterIds ?? throw new ArgumentNullException(nameof(shutterIds));
            InitialPosition = initialPosition ?? throw new ArgumentNullException(nameof(initialPosition));
            FullTravelTime = fullTravelTime;
        }

        public ShutterId[] ShutterIds { get; }

        public Position InitialPosition { get; }

        public TimeSpan FullTravelTime { get; }
    }
}
