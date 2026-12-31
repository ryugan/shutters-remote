using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StateChangeRecorder
    {
        public StateChangeRecorder(IDeviceBus bus)
        {
            bus.StateChanged += OnStateChanged;
        }

        public int Count { get; private set; }

        public DeviceState? Last { get; private set; }

        private void OnStateChanged(object sender, DeviceStateChangedEventArgs e)
        {
            Count++;
            Last = e.MotorState;
        }
    }
}
