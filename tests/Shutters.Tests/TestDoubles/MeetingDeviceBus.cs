using System;
using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Counts the orders that wait for their answer at the same time. Each answer takes a moment.</summary>
    public class MeetingDeviceBus : IDeviceBus
    {
        private readonly object _lock = new();
        private int _current;

        public event DeviceStateChangedHandler? StateChanged
        {
            add { }
            remove { }
        }

        public int OrderCount { get; private set; }

        public int MostAtOnce { get; private set; }

        /// <summary>Every order throws, like a bug in the middle of the program.</summary>
        public bool HasBug { get; set; }

        public void Open(DeviceId id)
        {
            Carry();
        }

        public void Close(DeviceId id)
        {
            Carry();
        }

        public void Stop(DeviceId id)
        {
            Carry();
        }

        public void GoTo(DeviceId id, Position motorPosition)
        {
            Carry();
        }

        public DeviceState ReadState(DeviceId id)
        {
            return DeviceState.WithUnknownPosition(DeviceMovement.Unknown);
        }

        private void Carry()
        {
            lock (_lock)
            {
                OrderCount++;
                _current++;
                MostAtOnce = _current > MostAtOnce ? _current : MostAtOnce;
            }

            Thread.Sleep(50);

            lock (_lock)
            {
                _current--;
            }

            if (HasBug)
            {
                throw new InvalidOperationException("bogue");
            }
        }
    }
}
