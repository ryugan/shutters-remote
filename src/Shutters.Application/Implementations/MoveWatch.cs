using System;
using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Asks the devices that gave no news after an order, in its own thread: a device that lost its power on the way
    /// says nothing by itself.
    /// </summary>
    public sealed class MoveWatch : IDisposable
    {
        private readonly IDeviceService _devices;
        private readonly IErrorMessageService _messages;
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly MoveWatchOptions _options;
        private readonly AutoResetEvent _stop = new(false);
        private bool _isDisposed;

        public MoveWatch(
            IDeviceService devices,
            IErrorMessageService messages,
            IStatusDisplay display,
            IErrorLog errors,
            MoveWatchOptions options)
        {
            _devices = devices ?? throw new ArgumentNullException(nameof(devices));
            _messages = messages ?? throw new ArgumentNullException(nameof(messages));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _errors = errors ?? throw new ArgumentNullException(nameof(errors));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public void Start()
        {
            new Thread(Watch).Start();
        }

        public void Dispose()
        {
            _isDisposed = true;
            _stop.Set();
        }

        private void Watch()
        {
            while (!_isDisposed)
            {
                try
                {
                    string message = _messages.DescribeResult(_devices.ReadSilentDevices(_options.Silence));

                    if (message.Length > 0)
                    {
                        _display.ShowMessage(LogLevel.Warning, nameof(MoveWatch), message);
                    }
                }
                catch (Exception error)
                {
                    // Without this thread, a silent device would never be noticed again.
                    _errors.Record(nameof(MoveWatch), error);
                }

                _stop.WaitOne(_options.Period, false);
            }
        }
    }
}
