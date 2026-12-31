using System;
using System.Collections;
using System.Threading;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Threads created once, that help to send the orders of a command. When they are all busy, the caller sends its
    /// orders without them.
    /// </summary>
    internal sealed class OrderWorkers : IDisposable
    {
        private readonly int _count;
        private readonly object _lock = new();
        private readonly ArrayList _waiting = new();
        private readonly AutoResetEvent _hasWork = new(false);
        private bool _isDisposed;

        public OrderWorkers(int count)
        {
            _count = count;

            for (int i = 0; i < count; i++)
            {
                new Thread(Run).Start();
            }
        }

        /// <param name="usefulCount">More threads than that would find nothing to do.</param>
        public void Help(GroupCommand command, int usefulCount)
        {
            lock (_lock)
            {
                for (int i = 0; i < usefulCount && i < _count; i++)
                {
                    _waiting.Add(command);
                }
            }

            _hasWork.Set();
        }

        public void Dispose()
        {
            _isDisposed = true;
            _hasWork.Set();
        }

        private void Run()
        {
            while (!_isDisposed)
            {
                GroupCommand? command = Take();

                if (command == null)
                {
                    _hasWork.WaitOne();
                }
                else
                {
                    command.Work();
                }
            }

            // One signal wakes one thread: each one wakes the next.
            _hasWork.Set();
        }

        private GroupCommand? Take()
        {
            lock (_lock)
            {
                if (_waiting.Count == 0)
                {
                    return null;
                }

                GroupCommand command = (GroupCommand)_waiting[0]!;
                _waiting.RemoveAt(0);

                if (_waiting.Count > 0)
                {
                    _hasWork.Set();
                }

                return command;
            }
        }
    }
}
