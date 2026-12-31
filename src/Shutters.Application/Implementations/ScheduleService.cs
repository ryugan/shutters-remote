using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Looks at what left since the previous check rather than at the current minute: a late check misses nothing, and
    /// two checks in the same minute run nothing twice. Called by a single thread.
    /// </summary>
    public class ScheduleService : IScheduleService
    {
        // Beyond that, opening the shutters would surprise more than it helps.
        private const int MaxLateMinutes = 15;
        private const int MaxClockCorrectionMinutes = 60;

        // Without the time, the device starts in 1970.
        private const int FirstPossibleYear = 2026;

        private readonly IScheduleRepository _schedules;
        private readonly ISettingsRepository _settings;
        private readonly IClock _clock;
        private DateTime _lastCheck = DateTime.MinValue;

        public ScheduleService(IScheduleRepository schedules, ISettingsRepository settings, IClock clock)
        {
            _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public bool IsTimeKnown => IsKnown(_clock.UtcNow);

        public Schedule[] TakeDue()
        {
            DateTime now = _clock.UtcNow;

            if (!IsKnown(now))
            {
                return [];
            }

            // First check, or a clock that was far ahead: start again from now.
            if (_lastCheck == DateTime.MinValue || now < _lastCheck.AddMinutes(-MaxClockCorrectionMinutes))
            {
                _lastCheck = now;
                return [];
            }

            // A clock set back a little: wait until it catches up, or the same departures would come again.
            if (now <= _lastCheck)
            {
                return [];
            }

            DateTime earliest = now.AddMinutes(-MaxLateMinutes);
            DateTime after = _lastCheck > earliest ? _lastCheck : earliest;
            _lastCheck = now;

            return FindDue(after, now);
        }

        private Schedule[] FindDue(DateTime after, DateTime until)
        {
            HouseTimeZone zone = _settings.Get().TimeZone;
            Schedule[] schedules = _schedules.GetAll();
            Schedule[] sorted = new Schedule[schedules.Length];
            DateTime[] departures = new DateTime[schedules.Length];
            int count = 0;

            foreach (Schedule schedule in schedules)
            {
                if (!schedule.IsEnabled || !schedule.TryFindDeparture(after, until, zone, out DateTime departure))
                {
                    continue;
                }

                int position = count++;

                while (position > 0 && departures[position - 1] > departure)
                {
                    sorted[position] = sorted[position - 1];
                    departures[position] = departures[position - 1];
                    position--;
                }

                sorted[position] = schedule;
                departures[position] = departure;
            }

            Schedule[] due = new Schedule[count];
            Array.Copy(sorted, due, count);

            return due;
        }

        private static bool IsKnown(DateTime time)
        {
            return time.Year >= FirstPossibleYear;
        }
    }
}
