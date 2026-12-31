using System;
using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    public sealed class SimulationOptions
    {
        /// <summary>Simulation value, not measured on a real device.</summary>
        public static readonly TimeSpan DefaultFullTravelTime = TimeSpan.FromSeconds(20);

        public SimulationOptions(DeviceId[] deviceIds, Position initialPosition, TimeSpan fullTravelTime)
        {
            if (fullTravelTime.Ticks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fullTravelTime));
            }

            DeviceIds = deviceIds ?? throw new ArgumentNullException(nameof(deviceIds));
            InitialPosition = initialPosition ?? throw new ArgumentNullException(nameof(initialPosition));
            FullTravelTime = fullTravelTime;
        }

        public DeviceId[] DeviceIds { get; }

        public Position InitialPosition { get; }

        public TimeSpan FullTravelTime { get; }
    }
}
