using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Notes every order that leaves, then lets the wrapped bus carry it out.</summary>
    public class SpyShutterBus : IShutterBus
    {
        private readonly IShutterBus _bus;

        public SpyShutterBus(IShutterBus bus)
        {
            _bus = bus;
        }

        public event ShutterStateChangedHandler? StateChanged
        {
            add { _bus.StateChanged += value; }
            remove { _bus.StateChanged -= value; }
        }

        /// <summary>For example "Close 1, GoTo 30 2, ", with the end of the address.</summary>
        public string Orders { get; private set; } = "";

        public void Open(ShutterId id)
        {
            Note("Open", id);
            _bus.Open(id);
        }

        public void Close(ShutterId id)
        {
            Note("Close", id);
            _bus.Close(id);
        }

        public void Stop(ShutterId id)
        {
            Note("Stop", id);
            _bus.Stop(id);
        }

        public void GoTo(ShutterId id, Position motorPosition)
        {
            Note("GoTo " + motorPosition.Percent.ToString(), id);
            _bus.GoTo(id, motorPosition);
        }

        public ShutterState ReadState(ShutterId id)
        {
            return _bus.ReadState(id);
        }

        public void Forget()
        {
            Orders = "";
        }

        private void Note(string order, ShutterId id)
        {
            Orders += order + " " + (id.IeeeAddress & 0xF).ToString() + ", ";
        }
    }
}
