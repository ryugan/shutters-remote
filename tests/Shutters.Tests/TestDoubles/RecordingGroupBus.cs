using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>A link that knows one group, made of these devices.</summary>
    public class RecordingGroupBus : RecordingDeviceBus, IDeviceGroupBus
    {
        public const int GroupNumber = 7;

        private readonly DeviceId[] _members;

        public RecordingGroupBus(params DeviceId[] members)
        {
            _members = members;
        }

        /// <summary>False while a device has not joined the group yet.</summary>
        public bool IsReady { get; set; } = true;

        public int FindCount { get; private set; }

        /// <summary>When set, a message for the group does not leave.</summary>
        public bool IsGroupFailing { get; set; }

        /// <summary>For example "1, 3 30, ": the number of the type of order, then the position.</summary>
        public string GroupOrders { get; private set; } = "";

        public int FindGroup(DeviceId[] ids)
        {
            FindCount++;

            if (ids.Length != _members.Length)
            {
                return 0;
            }

            for (int i = 0; i < ids.Length; i++)
            {
                if (!ids[i].Equals(_members[i]))
                {
                    return 0;
                }
            }

            return GroupNumber;
        }

        public bool IsGroupReady(int group)
        {
            return IsReady && group == GroupNumber;
        }

        public void SendToGroup(int group, DeviceOrderType type, Position? motorPosition)
        {
            if (IsGroupFailing)
            {
                throw new DeviceCommandException(ErrorCode.ModuleUnreachable, _members[0]);
            }

            GroupOrders += ((int)type).ToString() + (motorPosition == null ? "" : " " + motorPosition.Percent.ToString()) + ", ";
        }
    }
}
