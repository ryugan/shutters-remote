using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>
    /// Which device receives which order, with all that can be found before sending. Prepared once, for a scenario or a
    /// group, then sent as often as needed. It holds no state: neither a position nor whether a group is ready.
    /// </summary>
    public sealed class PreparedCommand
    {
        internal PreparedCommand(Device[] devices, DeviceOrder[] orders, int[] indexes, PreparedGroup[] groups)
        {
            Devices = devices;
            Orders = orders;
            Indexes = indexes;
            Groups = groups;
        }

        internal Device[] Devices { get; }

        /// <summary>At the place of each device.</summary>
        internal DeviceOrder[] Orders { get; }

        /// <summary>Where each device is in the list of the house, or -1.</summary>
        internal int[] Indexes { get; }

        /// <summary>What can leave in a single message.</summary>
        internal PreparedGroup[] Groups { get; }
    }
}
