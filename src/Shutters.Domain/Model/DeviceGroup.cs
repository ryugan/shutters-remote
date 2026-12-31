using System;

namespace Shutters.Domain.Model
{
    public sealed class DeviceGroup
    {
        public DeviceGroup(string name, Device[] devices)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom du groupe est vide.");
            }

            if (devices == null || devices.Length == 0)
            {
                throw new ArgumentException("Le groupe n'a aucun appareil.");
            }

            Name = name;
            Devices = devices;
        }

        public string Name { get; }

        public Device[] Devices { get; }
    }
}
