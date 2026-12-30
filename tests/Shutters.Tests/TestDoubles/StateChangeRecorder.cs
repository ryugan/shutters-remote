using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StateChangeRecorder
    {
        public StateChangeRecorder(IShutterBus bus)
        {
            bus.StateChanged += OnStateChanged;
        }

        public int Count { get; private set; }

        public ShutterState? Last { get; private set; }

        private void OnStateChanged(object sender, ShutterStateChangedEventArgs e)
        {
            Count++;
            Last = e.MotorState;
        }
    }
}
