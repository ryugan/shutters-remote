using System;

namespace Shutters.Domain.Model
{
    /// <summary>A scenario that leaves at a given time, on given days.</summary>
    public sealed class Schedule
    {
        public const int MaxRandomMinutes = 120;

        private const int DaysInWeek = 7;
        private const int MinutesInDay = 24 * 60;

        private readonly int _minuteOfDay;
        private readonly bool[] _days;
        private readonly int _randomMinutes;

        /// <param name="minuteOfDay">On the clock of the house, 0 at midnight.</param>
        /// <param name="days">One value per day, Sunday first like DayOfWeek.</param>
        /// <param name="randomMinutes">Largest shift, before or after the time.</param>
        public Schedule(string name, string scenarioName, int minuteOfDay, bool[] days, int randomMinutes, SchedulePresence presence, bool isEnabled)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom de la programmation est vide.");
            }

            if (days == null || days.Length != DaysInWeek || !HasOneDay(days))
            {
                throw new ArgumentException("La programmation n'a aucun jour.");
            }

            if (minuteOfDay < 0 || minuteOfDay >= MinutesInDay)
            {
                throw new ArgumentOutOfRangeException(nameof(minuteOfDay));
            }

            if (randomMinutes < 0 || randomMinutes > MaxRandomMinutes)
            {
                throw new ArgumentOutOfRangeException(nameof(randomMinutes));
            }

            Name = name;
            ScenarioName = scenarioName ?? throw new ArgumentNullException(nameof(scenarioName));
            Presence = presence;
            IsEnabled = isEnabled;
            _minuteOfDay = minuteOfDay;
            _days = days;
            _randomMinutes = randomMinutes;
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

            // Until the same day of the next week: today's departure may be over.
            for (int i = 0; i <= DaysInWeek + 1; i++)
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
            departure = zone.ToUtc(day.AddMinutes(_minuteOfDay + GetShift(day)));
            return _days[(int)day.DayOfWeek];
        }

        /// <summary>
        /// Computed from the day and the name rather than drawn: the device finds the same shift again after a restart.
        /// </summary>
        private int GetShift(DateTime day)
        {
            // FNV-1a, a well-known hash: the hash codes of nanoFramework may change with its version.
            uint hash = 2166136261;

            foreach (char letter in Name + (day.Ticks / TimeSpan.TicksPerDay).ToString())
            {
                hash = (hash ^ letter) * 16777619;
            }

            return (int)(hash % (uint)((2 * _randomMinutes) + 1)) - _randomMinutes;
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
