using System;

namespace Shutters.Domain.Model
{
    /// <summary>
    /// Finds the place of a device in a list without walking the list: this is done several times per order and per
    /// message received.
    /// </summary>
    public sealed class DeviceIndex
    {
        private const int Empty = -1;

        private readonly DeviceId[] _ids;

        // Places in the list. A free slot always remains, or a search for an absent address would never end.
        private readonly int[] _slots;
        private readonly int _mask;

        /// <param name="ids">For an address given twice, the first place is the one found.</param>
        public DeviceIndex(DeviceId[] ids)
        {
            _ids = ids ?? throw new ArgumentNullException(nameof(ids));
            int size = 4;

            while (size < ids.Length * 2)
            {
                size *= 2;
            }

            _mask = size - 1;
            _slots = new int[size];

            for (int i = 0; i < size; i++)
            {
                _slots[i] = Empty;
            }

            for (int i = 0; i < ids.Length; i++)
            {
                int slot = FindSlot(ids[i]);

                if (_slots[slot] == Empty)
                {
                    _slots[slot] = i;
                }
            }
        }

        public int Count => _ids.Length;

        public static DeviceIndex Of(Device[] devices)
        {
            if (devices == null)
            {
                throw new ArgumentNullException(nameof(devices));
            }

            DeviceId[] ids = new DeviceId[devices.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = devices[i].Id;
            }

            return new DeviceIndex(ids);
        }

        /// <summary>Returns -1 when the device is not in the list.</summary>
        public int Find(DeviceId id)
        {
            return _slots[FindSlot(id)];
        }

        /// <summary>The slot of this device, or the free one where it would be.</summary>
        private int FindSlot(DeviceId id)
        {
            ulong address = id.IeeeAddress;
            int slot = ((int)address ^ (int)(address >> 32)) & _mask;
            int place = _slots[slot];

            while (place != Empty && _ids[place].IeeeAddress != address)
            {
                slot = (slot + 1) & _mask;
                place = _slots[slot];
            }

            return slot;
        }
    }
}
