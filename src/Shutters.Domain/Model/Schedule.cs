using System;

namespace Shutters.Domain.Model
{
    /// <summary>A scenario that leaves at a given time, on given days.</summary>
    public sealed class Schedule
    {
        public static readonly TimeSpan MaxRandomShift = new(2, 0, 0);

        private const int DaysInWeek = 7;

        private readonly ScheduleTime _time;
        private readonly bool[] _days;
        private readonly TimeSpan _randomShift;

        /// <param name="days">One value per day, Sunday first like DayOfWeek.</param>
        /// <param name="randomShift">Largest shift, before or after the time. Drawn in whole minutes.</param>
        public Schedule(string name, string scenarioName, ScheduleTime time, bool[] days, TimeSpan randomShift, SchedulePresence presence, bool isEnabled)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom de la programmation est vide.");
            }

            if (days == null || days.Length != DaysInWeek || !HasOneDay(days))
            {
                throw new ArgumentException("La programmation n'a aucun jour.");
            }

            if (randomShift < TimeSpan.Zero || randomShift > MaxRandomShift)
            {
                throw new ArgumentOutOfRangeException(nameof(randomShift));
            }

            Name = name;
            ScenarioName = scenarioName ?? throw new ArgumentNullException(nameof(scenarioName));
            Presence = presence;
            IsEnabled = isEnabled;
            _time = time ?? throw new ArgumentNullException(nameof(time));
            _days = days;
            _randomShift = randomShift;
        }

        public string Name { get; }

        public string ScenarioName { get; }

        public SchedulePresence Presence { get; }

        public bool IsEnabled { get; }

        /// <summary>False for a disabled schedule, and for one that waits for the house to be empty or occupied.</summary>
        public bool AppliesWhen(bool isAway)
        {
            return IsEnabled
                && (Presence == SchedulePresence.Always || Presence == SchedulePresence.Away == isAway);
        }

        /// <summary>
        /// Finds the departure after the first instant, up to the second one included. Both are in UTC and close to
        /// each other: only the days around the second one are looked at.
        /// </summary>
        public bool TryFindDeparture(DateTime after, DateTime until, HouseTimeZone zone, out DateTime departure)
        {
            DateTime today = zone.ToLocal(until).Date;

            // The day after too: a random shift can bring its departure before midnight.
            for (int i = 1; i >= -1; i--)
            {
                if (TryGetDeparture(today.AddDays(i), zone, out departure) && departure > after && departure <= until)
                {
                    return true;
                }
            }

            departure = DateTime.MinValue;
            return false;
        }

        /// <summary>Finds the first departure after an instant in UTC, within the week that follows.</summary>
        public bool TryFindNext(DateTime after, HouseTimeZone zone, out DateTime departure)
        {
            DateTime today = zone.ToLocal(after).Date;

            // From the day before, whose random shift can bring its departure after midnight, until the same day of the
            // next week: today's departure may be over.
            for (int i = -1; i <= DaysInWeek + 1; i++)
            {
                if (TryGetDeparture(today.AddDays(i), zone, out departure) && departure > after)
                {
                    return true;
                }
            }

            departure = DateTime.MinValue;
            return false;
        }

        private bool TryGetDeparture(DateTime day, HouseTimeZone zone, out DateTime departure)
        {
            departure = DateTime.MinValue;

            if (!_days[(int)day.DayOfWeek] || !_time.TryGetLocal(day, GetShift(day), zone, out DateTime local))
            {
                return false;
            }

            departure = zone.ToUtc(local);
            return true;
        }

        /// <summary>
        /// Computed from the day and the name rather than drawn: the device finds the same shift again after a restart.
        /// </summary>
        private TimeSpan GetShift(DateTime day)
        {
            if (_randomShift == TimeSpan.Zero)
            {
                return TimeSpan.Zero;
            }

            // FNV-1a, a well-known hash: the hash codes of nanoFramework may change with its version.
            uint hash = 2166136261;

            foreach (char letter in Name + (day.Ticks / TimeSpan.TicksPerDay).ToString())
            {
                hash = (hash ^ letter) * 16777619;
            }

            // The end of MurmurHash3. Without it, two days in a row, which differ by one digit, give close shifts.
            hash = (hash ^ (hash >> 16)) * 0x85EBCA6B;
            hash = (hash ^ (hash >> 13)) * 0xC2B2AE35;
            hash ^= hash >> 16;

            int largest = (int)(_randomShift.Ticks / TimeSpan.TicksPerMinute);
            int minutes = (int)(hash % (uint)((2 * largest) + 1)) - largest;
            return new TimeSpan(0, minutes, 0);
        }

        private static bool HasOneDay(bool[] days)
        {
            foreach (bool day in days)
            {
                if (day)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
