using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Looks at what left since the previous check rather than at the current minute: a late check misses nothing, and
    /// two checks in the same minute run nothing twice. The last check is kept on the disk, so a restart neither.
    /// </summary>
    public class ScheduleService : IScheduleService
    {
        // Beyond that, opening the shutters would surprise more than it helps.
        private static readonly TimeSpan MaxDelay = new(0, 15, 0);
        private static readonly TimeSpan MaxClockCorrection = new(1, 0, 0);

        // Without the time, the device starts in 1970.
        private const int FirstPossibleYear = 2026;

        private readonly IScheduleRepository _schedules;
        private readonly ISettingsRepository _settings;
        private readonly IClock _clock;
        private readonly IScheduleStateRepository _states;
        private readonly object _lock = new();
        private DateTime _lastCheck;

        public ScheduleService(IScheduleRepository schedules, ISettingsRepository settings, IScheduleStateRepository states, IClock clock)
        {
            _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _states = states ?? throw new ArgumentNullException(nameof(states));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));

            ScheduleState state = states.Load();
            IsSuspended = state.IsSuspended;
            IsAway = state.IsAway;
            _lastCheck = state.LastCheck;
        }

        public bool IsTimeKnown => IsKnown(_clock.UtcNow);

        public bool IsSuspended { get; private set; }

        public bool IsAway { get; private set; }

        public void SetSuspended(bool isSuspended)
        {
            lock (_lock)
            {
                IsSuspended = isSuspended;
                Save();
            }
        }

        public void SetAway(bool isAway)
        {
            lock (_lock)
            {
                IsAway = isAway;
                Save();
            }
        }

        public Schedule[] TakeDue()
        {
            lock (_lock)
            {
                return TakeDueNow();
            }
        }

        public NextDepartureDto? FindNext()
        {
            DateTime now = _clock.UtcNow;

            if (IsSuspended || !IsKnown(now))
            {
                return null;
            }

            HouseTimeZone zone = _settings.Get().TimeZone;
            Schedule? next = null;
            DateTime first = DateTime.MaxValue;

            foreach (Schedule schedule in _schedules.GetAll())
            {
                if (schedule.AppliesWhen(IsAway) && schedule.TryFindNext(now, zone, out DateTime departure) && departure < first)
                {
                    next = schedule;
                    first = departure;
                }
            }

            return next == null ? null : new NextDepartureDto(next.Name, zone.ToLocal(first));
        }

        private Schedule[] TakeDueNow()
        {
            DateTime now = _clock.UtcNow;

            if (!IsKnown(now))
            {
                return [];
            }

            // First check, or a clock that was far ahead: start again from now.
            if (_lastCheck == DateTime.MinValue || now < _lastCheck - MaxClockCorrection)
            {
                _lastCheck = now;
                Save();
                return [];
            }

            // A clock set back a little: wait until it catches up, or the same departures would come again.
            if (now <= _lastCheck)
            {
                return [];
            }

            DateTime earliest = now - MaxDelay;
            DateTime after = _lastCheck > earliest ? _lastCheck : earliest;
            _lastCheck = now;

            Schedule[] due = IsSuspended ? [] : FindDue(after, now);

            // Before the orders leave: after a power cut at the wrong time, a lost departure is better than two.
            if (due.Length > 0)
            {
                Save();
            }

            return due;
        }

        private void Save()
        {
            _states.Save(new ScheduleState(IsSuspended, IsAway, _lastCheck));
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
                if (!schedule.AppliesWhen(IsAway) || !schedule.TryFindDeparture(after, until, zone, out DateTime departure))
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
