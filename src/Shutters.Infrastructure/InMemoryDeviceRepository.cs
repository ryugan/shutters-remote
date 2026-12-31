using System;
using System.Collections;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    public class InMemoryDeviceRepository : IDeviceRepository
    {
        private readonly Device[] _devices;
        private readonly DeviceIndex _index;
        private readonly Hashtable _byName = [];

        public InMemoryDeviceRepository(Device[] devices)
        {
            _devices = devices ?? throw new ArgumentNullException(nameof(devices));

            _index = DeviceIndex.Of(devices);

            foreach (Device device in devices)
            {
                if (FindById(device.Id) != device || _byName.Contains(device.Name))
                {
                    throw new ArgumentException("L'appareil « " + device.Name + " » est en double.");
                }

                _byName.Add(device.Name, device);
            }
        }

        public Device[] GetAll()
        {
            return (Device[])_devices.Clone();
        }

        public Device? FindById(DeviceId id)
        {
            int index = _index.Find(id);

            return index < 0 ? null : _devices[index];
        }

        public Device? FindByName(string name)
        {
            return _byName[name] as Device;
        }

        public bool IsIgnored(string name)
        {
            return false;
        }
    }
}
