using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Notes every order that leaves, then lets the wrapped bus carry it out.</summary>
    public class SpyDeviceBus : IDeviceBus
    {
        private readonly IDeviceBus _bus;

        public SpyDeviceBus(IDeviceBus bus)
        {
            _bus = bus;
        }

        public event DeviceStateChangedHandler? StateChanged
        {
            add { _bus.StateChanged += value; }
            remove { _bus.StateChanged -= value; }
        }

        /// <summary>For example "Close 1, GoTo 30 2, ", with the end of the address.</summary>
        public string Orders { get; private set; } = "";

        public void Open(DeviceId id)
        {
            Note("Open", id);
            _bus.Open(id);
        }

        public void Close(DeviceId id)
        {
            Note("Close", id);
            _bus.Close(id);
        }

        public void Stop(DeviceId id)
        {
            Note("Stop", id);
            _bus.Stop(id);
        }

        public void GoTo(DeviceId id, Position motorPosition)
        {
            Note("GoTo " + motorPosition.Percent.ToString(), id);
            _bus.GoTo(id, motorPosition);
        }

        public DeviceState ReadState(DeviceId id)
        {
            return _bus.ReadState(id);
        }

        public void Forget()
        {
            Orders = "";
        }

        private void Note(string order, DeviceId id)
        {
            Orders += order + " " + (id.IeeeAddress & 0xF).ToString() + ", ";
        }
    }
}
