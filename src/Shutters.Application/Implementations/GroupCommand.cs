using System;
using System.Threading;
using Shutters.Application.Dto;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <param name="place">Place of the device in the list.</param>
    internal delegate void DeviceAction(int place);

    /// <summary>One order for several devices. A device that fails is reported and does not stop the others.</summary>
    internal sealed class GroupCommand
    {
        private readonly Device[] _devices;
        private readonly DeviceAction _action;
        private readonly DeviceFailureDto?[] _failures;
        private readonly object _lock = new();

        // Null when the caller does everything.
        private readonly AutoResetEvent? _idle;
        private int _next;
        private int _inProgress;
        private Exception? _bug;

        private GroupCommand(Device[] devices, DeviceAction action, bool isShared)
        {
            _devices = devices;
            _action = action;
            _failures = new DeviceFailureDto?[devices.Length];
            _idle = isShared ? new AutoResetEvent(false) : null;
        }

        /// <param name="workers">Without them, everything is done by the caller, in the order of the list.</param>
        public static GroupCommandResultDto Send(Device[] devices, DeviceAction action, OrderWorkers? workers = null)
        {
            bool isShared = workers != null && devices.Length > 1;
            GroupCommand command = new(devices, action, isShared);

            if (isShared)
            {
                // The caller is one of the workers.
                workers!.Help(command, devices.Length - 1);
            }

            command.Work();
            command.WaitForTheOthers();

            return command._bug == null ? command.GetResult() : throw command._bug;
        }

        /// <summary>Carries out what is left. Returns at once when there is nothing.</summary>
        public void Work()
        {
            for (int place = TakeNext(); place >= 0; place = TakeNext())
            {
                Exception? bug = null;

                try
                {
                    _action(place);
                }
                catch (DeviceErrorException error)
                {
                    _failures[place] = new DeviceFailureDto(_devices[place], error.Code);
                }
                catch (Exception error)
                {
                    // A bug stops everything, and is given to the caller whatever the thread.
                    bug = error;
                }

                EndOne(bug);
            }
        }

        /// <summary>Returns -1 when nothing is left to do.</summary>
        private int TakeNext()
        {
            lock (_lock)
            {
                if (_next == _devices.Length || _bug != null)
                {
                    return -1;
                }

                _inProgress++;
                return _next++;
            }
        }

        private void EndOne(Exception? bug)
        {
            lock (_lock)
            {

                if (_bug == null)
                {
                    _bug = bug;
                }

                _inProgress--;

                if (_inProgress == 0 && _idle != null)
                {
                    _idle.Set();
                }
            }
        }

        /// <summary>Once nothing is left to take: only what others still carry out has to end.</summary>
        private void WaitForTheOthers()
        {
            while (HasInProgress())
            {
                _idle!.WaitOne();
            }
        }

        private bool HasInProgress()
        {
            lock (_lock)
            {
                return _inProgress > 0;
            }
        }

        private GroupCommandResultDto GetResult()
        {
            int count = 0;

            foreach (DeviceFailureDto? failure in _failures)
            {
                count += failure != null ? 1 : 0;
            }

            DeviceFailureDto[] reported = new DeviceFailureDto[count];
            count = 0;

            foreach (DeviceFailureDto? failure in _failures)
            {
                if (failure != null)
                {
                    reported[count++] = failure;
                }
            }

            return new GroupCommandResultDto(_devices.Length, reported);
        }
    }
}
