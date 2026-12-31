using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Devices that obey the same message, once each of them has confirmed that it is a member.</summary>
    public sealed class ZigbeeGroup
    {
        // Far from the first numbers, which a wall remote may use for its own group.
        private const int FirstNumber = 0x4000;
        private const int NumberMask = 0x3FFF;

        private readonly DeviceIndex _index;

        public ZigbeeGroup(DeviceId[] members)
        {
            Members = members;
            Number = ComputeNumber(members);
            Digits = Number.ToString("X4");
            _index = new DeviceIndex(members);
        }

        public DeviceId[] Members { get; }

        public int Number { get; }

        /// <summary>The number as the protocol writes it.</summary>
        public string Digits { get; }

        /// <summary>False until every member has answered: an incomplete group would leave some of them behind.</summary>
        public bool IsConfirmed { get; set; }

        /// <summary>
        /// Computed from the members, in any order. A group whose list changes gets another number: a former member,
        /// which still keeps the old one, does not move with the new group.
        /// </summary>
        public static int ComputeNumber(DeviceId[] members)
        {
            ulong sum = 0;

            foreach (DeviceId member in members)
            {
                ulong mixed = member.IeeeAddress * 0x9E3779B97F4A7C15;
                sum += mixed ^ (mixed >> 32);
            }

            sum *= 0x9E3779B97F4A7C15;

            return FirstNumber + (int)((sum >> 40) & NumberMask);
        }

        public bool HasSameMembers(DeviceId[] ids)
        {
            if (ids.Length != Members.Length)
            {
                return false;
            }

            foreach (DeviceId id in ids)
            {
                if (_index.Find(id) < 0)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
