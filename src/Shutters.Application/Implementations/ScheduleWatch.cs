using System;
using System.Threading;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>Runs the scenarios of the schedules when they leave, in its own thread.</summary>
    public sealed class ScheduleWatch : IDisposable
    {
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
            string shownSituation = "";

            while (!_isDisposed)
            {
                try
                {
                    if (!isWaitingForTime && !_schedules.IsTimeKnown)
                    {
                        isWaitingForTime = true;
                        _display.ShowMessage(LogLevel.Warning, nameof(ScheduleWatch), "Heure inconnue : aucune programmation ne partira avant de la recevoir.");
                    }

                    Schedule[] due = _schedules.TakeDue();

                    foreach (Schedule schedule in due)
                    {
                        Run(schedule);
                    }

                    // The next departure only changes with one of these.
                    string situation = _schedules.IsTimeKnown + " " + _schedules.IsSuspended + " " + _schedules.IsAway;

                    if (_schedules.IsTimeKnown && (due.Length > 0 || situation != shownSituation))
                    {
                        shownSituation = situation;
                        _display.ShowMessage(LogLevel.Information, nameof(ScheduleWatch), DescribeNext());
                    }
                }
                catch (Exception error)
                {
                    // Without this thread, no schedule would ever leave again.
                    _errors.Record(nameof(ScheduleWatch), error);
                }

                _stop.WaitOne(_options.Period, false);
            }
        }

        private string DescribeNext()
        {
            if (_schedules.IsSuspended)
            {
                return "Programmations suspendues.";
            }

            NextDepartureDto? next = _schedules.FindNext();

            return next == null
                ? "Aucune programmation prévue."
                : "Prochaine programmation : « " + next.ScheduleName + " », le "
                    + next.LocalTime.ToString("dd/MM/yyyy") + " à " + next.LocalTime.ToString("HH:mm") + ".";
        }

        /// <summary>A bug in one scenario must not take away those that leave at the same time.</summary>
        private void Run(Schedule schedule)
        {
            try
            {
                _display.ShowMessage(LogLevel.Information, nameof(ScheduleWatch), "Programmation « " + schedule.Name + " » : « " + schedule.ScenarioName + " ».");
                string message = _messages.DescribeResult(_scenarios.Run(schedule.ScenarioName));

                if (message.Length > 0)
                {
                    _display.ShowMessage(LogLevel.Warning, nameof(ScheduleWatch), message);
                }
            }
            catch (Exception error)
            {
                _errors.Record(nameof(ScheduleWatch), error);
            }
        }
    }
}
