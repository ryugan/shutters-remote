using System;
using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>Runs the scenarios of the schedules when they leave, in its own thread.</summary>
    public sealed class ScheduleWatch : IDisposable
    {
        private const string Origin = "Programmations";

        private readonly IScheduleService _schedules;
        private readonly IScenarioService _scenarios;
        private readonly IErrorMessageService _messages;
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly ScheduleWatchOptions _options;
        private readonly AutoResetEvent _stop = new(false);
        private bool _isDisposed;

        public ScheduleWatch(
            IScheduleService schedules,
            IScenarioService scenarios,
            IErrorMessageService messages,
            IStatusDisplay display,
            IErrorLog errors,
            ScheduleWatchOptions options)
        {
            _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
            _scenarios = scenarios ?? throw new ArgumentNullException(nameof(scenarios));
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
            bool isWaitingForTime = false;

            while (!_isDisposed)
            {
                try
                {
                    if (!isWaitingForTime && !_schedules.IsTimeKnown)
                    {
                        isWaitingForTime = true;
                        _display.ShowMessage("Heure inconnue : aucune programmation ne partira avant de la recevoir.");
                    }

                    foreach (Schedule schedule in _schedules.TakeDue())
                    {
                        Run(schedule);
                    }
                }
                catch (Exception error)
                {
                    // Without this thread, no schedule would ever leave again.
                    _errors.Record(Origin, error);
                }

                _stop.WaitOne(_options.Period, false);
            }
        }

        /// <summary>A bug in one scenario must not take away those that leave at the same time.</summary>
        private void Run(Schedule schedule)
        {
            try
            {
                _display.ShowMessage("Programmation « " + schedule.Name + " » : « " + schedule.ScenarioName + " ».");
                string message = _messages.DescribeResult(_scenarios.Run(schedule.ScenarioName));

                if (message.Length > 0)
                {
                    _display.ShowMessage(message);
                }
            }
            catch (Exception error)
            {
                _errors.Record(Origin, error);
            }
        }
    }
}
