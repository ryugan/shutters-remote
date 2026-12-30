using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    /// <summary>Ten fake shutters with fake addresses.</summary>
    public static class DemoShutters
    {
        private const int Count = 10;
        private const ulong FirstAddress = 0x00124B0000000001;

        public static Shutter[] Create()
        {
            Shutter[] shutters = new Shutter[Count];

            for (int i = 0; i < Count; i++)
            {
                shutters[i] = new Shutter(new ShutterId(FirstAddress + (ulong)i), "Volet simulé " + (i + 1).ToString());
            }

            return shutters;
        }
    }
}
