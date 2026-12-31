using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>The part of a command that a group of the network covers.</summary>
    internal sealed class PreparedGroup
    {
        public PreparedGroup(int number, DeviceOrder order, Position? motorPosition, int[] places, int[] indexes)
        {
            Number = number;
            Order = order;
            MotorPosition = motorPosition;
            Places = places;
            Indexes = indexes;
        }

        public int Number { get; }

        public DeviceOrder Order { get; }

        /// <summary>The same for all of them. Only for "go to".</summary>
        public Position? MotorPosition { get; }

        /// <summary>Places in the command.</summary>
        public int[] Places { get; }

        /// <summary>Places in the list of the house, in increasing order: their locks are taken in this order.</summary>
        public int[] Indexes { get; }
    }
}
