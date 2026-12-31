using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class RecordingShutterBus : IShutterBus
    {
        public event ShutterStateChangedHandler? StateChanged;

        /// <summary>When set, every order fails with this code.</summary>
        public bool IsFailing { get; set; }

        public ErrorCode FailureCode { get; set; }

        /// <summary>The next order leaves at once, but its answer takes this time, in milliseconds.</summary>
        public int NextAnswerDelay { get; set; }

        public int ReadCount { get; private set; }

        /// <summary>When set, a reading of this shutter fails.</summary>
        public ShutterId? SilentShutter { get; set; }

        public int OrderCount { get; private set; }

        public string LastOrder { get; private set; } = "";

        public ShutterState State { get; set; } = ShutterState.WithUnknownPosition(ShutterMovement.Unknown);

        /// <summary>When set, signalled during the next reading, just before its older answer.</summary>
        public ShutterState? StateSignalledWhileReading { get; set; }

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
            ReadCount++;

            if (id.Equals(SilentShutter))
            {
                throw new ShutterCommandException(ErrorCode.ShutterUnreachable, id);
            }

            if (StateSignalledWhileReading != null)
            {
                Signal(id, StateSignalledWhileReading);
                StateSignalledWhileReading = null;
            }

            return State;
        }

        public void Signal(ShutterId id, ShutterState motorState)
        {
            StateChanged?.Invoke(this, new ShutterStateChangedEventArgs(id, motorState));
        }

        private void Record(string order, ShutterId id)
        {
            if (IsFailing)
            {
                throw new ShutterCommandException(FailureCode, id);
            }

            OrderCount++;
            LastOrder = order + " " + id.IeeeAddress.ToString();

            int delay = NextAnswerDelay;
            NextAnswerDelay = 0;
            Thread.Sleep(delay);
        }
    }
}
