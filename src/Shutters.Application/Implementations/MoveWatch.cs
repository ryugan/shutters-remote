using System;
using System.Threading;
using Shutters.Domain;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Asks the shutters that gave no news after an order, in its own thread: a shutter that lost its power on the way
    /// says nothing by itself.
    /// </summary>
    public sealed class MoveWatch : IDisposable
    {
        private readonly IShutterService _shutters;
        private readonly IErrorMessageService _messages;
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly MoveWatchOptions _options;
        private readonly AutoResetEvent _stop = new(false);
        private bool _isDisposed;

        public MoveWatch(
            IShutterService shutters,
            IErrorMessageService messages,
            IStatusDisplay display,
            IErrorLog errors,
            MoveWatchOptions options)
        {
            _shutters = shutters ?? throw new ArgumentNullException(nameof(shutters));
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
                    string message = _messages.DescribeResult(_shutters.ReadSilentShutters(_options.SilenceSeconds));

                    if (message.Length > 0)
                    {
                        _display.ShowMessage(message);
                    }
                }
                catch (Exception error)
                {
                    // Without this thread, a silent shutter would never be noticed again.
                    _errors.Record("Surveillance des volets silencieux", error);
                }

                _stop.WaitOne(_options.Period, false);
            }
        }
    }
}
