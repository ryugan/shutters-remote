using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class RecordingShutterBus : IShutterBus
    {
        public event ShutterStateChangedHandler? StateChanged;

        public int OrderCount { get; private set; }

        public string LastOrder { get; private set; } = "";

        public ShutterState State { get; set; } = ShutterState.WithUnknownPosition(ShutterMovement.Unknown);

        public void Open(ShutterId id)
        {
            Record("Open", id);
        }

        public void Close(ShutterId id)
        {
            Record("Close", id);
        }

        public void Stop(ShutterId id)
        {
            Record("Stop", id);
        }

        public void GoTo(ShutterId id, Position motorPosition)
        {
            Record("GoTo " + motorPosition.Percent.ToString(), id);
        }

        public ShutterState ReadState(ShutterId id)
        {
            return State;
        }

        public void Signal(ShutterId id, ShutterState motorState)
        {
            StateChanged?.Invoke(this, new ShutterStateChangedEventArgs(id, motorState));
        }

        private void Record(string order, ShutterId id)
        {
            OrderCount++;
            LastOrder = order + " " + id.IeeeAddress.ToString();
        }
    }
}
