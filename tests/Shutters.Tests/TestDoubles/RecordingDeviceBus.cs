using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class RecordingDeviceBus : IDeviceBus
    {
        public event DeviceStateChangedHandler? StateChanged;

        /// <summary>When set, every order fails with this code.</summary>
        public bool IsFailing { get; set; }

        public ErrorCode FailureCode { get; set; }

        /// <summary>The next order leaves at once, but its answer takes this time, in milliseconds.</summary>
        public int NextAnswerDelay { get; set; }

        public int ReadCount { get; private set; }

        /// <summary>When set, a reading of this shutter fails.</summary>
        public DeviceId? SilentDevice { get; set; }

        public int OrderCount { get; private set; }

        public string LastOrder { get; private set; } = "";

        public DeviceState State { get; set; } = DeviceState.WithUnknownPosition(DeviceMovement.Unknown);

        /// <summary>When set, signalled during the next reading, just before its older answer.</summary>
        public DeviceState? StateSignalledWhileReading { get; set; }

        public void Open(DeviceId id)
        {
            Record("Open", id);
        }

        public void Close(DeviceId id)
        {
            Record("Close", id);
        }

        public void Stop(DeviceId id)
        {
            Record("Stop", id);
        }

        public void GoTo(DeviceId id, Position motorPosition)
        {
            Record("GoTo " + motorPosition.Percent.ToString(), id);
        }

        public DeviceState ReadState(DeviceId id)
        {
            ReadCount++;

            if (id.Equals(SilentDevice))
            {
                throw new DeviceCommandException(ErrorCode.DeviceUnreachable, id);
            }

            if (StateSignalledWhileReading != null)
            {
                Signal(id, StateSignalledWhileReading);
                StateSignalledWhileReading = null;
            }

            return State;
        }

        public void Signal(DeviceId id, DeviceState motorState)
        {
            StateChanged?.Invoke(this, new DeviceStateChangedEventArgs(id, motorState));
        }

        private void Record(string order, DeviceId id)
        {
            if (IsFailing)
            {
                throw new DeviceCommandException(FailureCode, id);
            }

            OrderCount++;
            LastOrder = order + " " + id.IeeeAddress.ToString();

            int delay = NextAnswerDelay;
            NextAnswerDelay = 0;
            Thread.Sleep(delay);
        }
    }
}
