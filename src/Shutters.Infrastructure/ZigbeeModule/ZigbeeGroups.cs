using System.Collections;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The groups to create on the network: all the devices, then each group of the configuration.</summary>
    public sealed class ZigbeeGroups
    {
        private readonly ZigbeeGroup[] _groups;

        public ZigbeeGroups(Device[] devices, DeviceGroup[] groups)
        {
            ArrayList kept = [];
            AddTo(kept, devices);

            foreach (DeviceGroup group in groups)
            {
                AddTo(kept, group.Devices);
            }

            _groups = new ZigbeeGroup[kept.Count];

            for (int i = 0; i < _groups.Length; i++)
            {
                _groups[i] = (ZigbeeGroup)kept[i]!;
            }
        }

        public ZigbeeGroup[] GetAll()
        {
            return _groups;
        }

        /// <summary>Returns null when these devices form no group.</summary>
        public ZigbeeGroup? Find(DeviceId[] ids)
        {
            ZigbeeGroup? group = FindByNumber(ZigbeeGroup.ComputeNumber(ids));

            return group != null && group.HasSameMembers(ids) ? group : null;
        }

        public ZigbeeGroup? FindByNumber(int number)
        {
            foreach (ZigbeeGroup group in _groups)
            {
                if (group.Number == number)
                {
                    return group;
                }
            }

            return null;
        }

        /// <summary>
        /// Two groups of the configuration can have the same members: one is enough. Two different ones with the same
        /// number would move each other's devices: the second one is left out, and its devices are asked one by one.
        /// </summary>
        private static void AddTo(ArrayList groups, Device[] devices)
        {
            if (devices.Length < 2)
            {
                return;
            }

            DeviceId[] ids = new DeviceId[devices.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = devices[i].Id;
            }

            ZigbeeGroup added = new(ids);

            foreach (ZigbeeGroup group in groups)
            {
                if (group.Number == added.Number)
                {
                    return;
                }
            }

            groups.Add(added);
        }
    }
}
