using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    /// <summary>Ten fake shutters with fake addresses.</summary>
    public static class DemoShutters
    {
        private const int Count = 10;
        private const ulong FirstAddress = 0x00124B0000000001;

        public static Device[] Create()
        {
            Device[] devices = new Device[Count];

            for (int i = 0; i < Count; i++)
            {
                devices[i] = new Shutter(new DeviceId(FirstAddress + (ulong)i), "Volet simulé " + (i + 1).ToString());
            }

            return devices;
        }
    }
}
