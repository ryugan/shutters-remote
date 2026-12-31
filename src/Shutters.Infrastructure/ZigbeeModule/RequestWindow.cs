using System;
using System.Threading;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>
    /// Limits the requests that wait for their answer at the same time. Each one takes a slot. A HELLO cancels the
    /// others: it is sent alone, once they are over.
    /// </summary>
    public sealed class RequestWindow
    {
        private readonly object _lock = new();
        private readonly bool[] _isTaken;
        private readonly AutoResetEvent _slotFree = new(false);
        private readonly AutoResetEvent _allFree = new(false);
        private int _takenCount;
        private int _waitingCount;
        private int _waitingToBeAlone;
        private bool _isAlone;

        public RequestWindow(int size)
        {
            _isTaken = new bool[size >= 1 ? size : throw new ArgumentOutOfRangeException(nameof(size))];
        }

        /// <summary>
        /// Waits for a slot, and returns it. The one who wants to be alone goes first, then the ones who already wait:
        /// an order does not wait for every reading of a thread that comes back at once.
        /// </summary>
        public int Enter()
        {
            int slot = TryTake(false);

            while (slot < 0)
            {
                _slotFree.WaitOne();
                slot = TryTake(true);
            }

            return slot;
        }

        public void Leave(int slot)
        {
            lock (_lock)
            {
                Free(slot);
            }
        }

        /// <summary>Waits until nobody else is there. Nobody enters until <see cref="LeaveAlone"/>.</summary>
        public void EnterAlone()
        {
            lock (_lock)
            {
                _waitingToBeAlone++;
            }

            WaitToBeAlone();
        }

        /// <summary>Gives a slot back and waits to be alone, without letting anyone in between.</summary>
        public void BecomeAlone(int slot)
        {
            lock (_lock)
            {
                _waitingToBeAlone++;
                Free(slot);
            }

            WaitToBeAlone();
        }

        public void LeaveAlone()
        {
            lock (_lock)
            {
                _isAlone = false;
                WakeNext();
            }
        }

        private int TryTake(bool hasWaited)
        {
            lock (_lock)
            {
                if (_isAlone || _waitingToBeAlone > 0 || _takenCount == _isTaken.Length || (!hasWaited && _waitingCount > 0))
                {
                    _waitingCount += hasWaited ? 0 : 1;
                    return -1;
                }

                _waitingCount -= hasWaited ? 1 : 0;

                int slot = 0;

                while (_isTaken[slot])
                {
                    slot++;
                }

                _isTaken[slot] = true;
                _takenCount++;

                // Two slots freed in a row only wake one thread: it wakes the next one.
                WakeNext();

                return slot;
            }
        }

        private void WaitToBeAlone()
        {
            while (!TryBeAlone())
            {
                _allFree.WaitOne();
            }
        }

        private bool TryBeAlone()
        {
            lock (_lock)
            {
                if (_isAlone || _takenCount > 0)
                {
                    return false;
                }

                _isAlone = true;
                _waitingToBeAlone--;

                return true;
            }
        }

        /// <summary>Only with the lock.</summary>
        private void Free(int slot)
        {
            _isTaken[slot] = false;
            _takenCount--;
            WakeNext();
        }

        /// <summary>Only with the lock.</summary>
        private void WakeNext()
        {
            if (_waitingToBeAlone > 0)
            {
                if (_takenCount == 0)
                {
                    _allFree.Set();
                }
            }
            else if (_takenCount < _isTaken.Length)
            {
                _slotFree.Set();
            }
        }
    }
}
