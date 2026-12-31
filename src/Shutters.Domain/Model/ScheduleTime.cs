using System;

namespace Shutters.Domain.Model
{
    /// <summary>The time of a schedule on the clock of the house: fixed, or following the sun.</summary>
    public sealed class ScheduleTime
    {
        public const int LastMinuteOfDay = (24 * 60) - 1;
        public const int MaxOffsetMinutes = 240;

        private readonly Location? _location;
        private readonly SunEvent _sunEvent;
        private readonly int _minutes;
        private readonly int _notBefore;
        private readonly int _notAfter;

        private ScheduleTime(Location? location, SunEvent sunEvent, int minutes, int notBefore, int notAfter)
        {
            _location = location;
            _sunEvent = sunEvent;
            _minutes = minutes;
            _notBefore = notBefore;
            _notAfter = notAfter;
        }

        /// <param name="minuteOfDay">0 at midnight.</param>
        public static ScheduleTime At(int minuteOfDay)
        {
            return IsMinuteOfDay(minuteOfDay)
                ? new ScheduleTime(null, SunEvent.Sunrise, minuteOfDay, 0, LastMinuteOfDay)
                : throw new ArgumentOutOfRangeException(nameof(minuteOfDay));
        }

        /// <param name="offset">Minutes after the event, or before it when negative.</param>
        /// <param name="notBefore">Minute of the day. An earlier time is brought back to it, never cancelled.</param>
        /// <param name="notAfter">Minute of the day. A later time is brought back to it, never cancelled.</param>
        public static ScheduleTime AtSun(
            SunEvent sunEvent,
            Location location,
            int offset = 0,
            int notBefore = 0,
            int notAfter = LastMinuteOfDay)
        {
            if (offset < -MaxOffsetMinutes || offset > MaxOffsetMinutes)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            if (!IsMinuteOfDay(notBefore) || !IsMinuteOfDay(notAfter) || notBefore > notAfter)
            {
                throw new ArgumentOutOfRangeException(nameof(notBefore));
            }

            return new ScheduleTime(
                location ?? throw new ArgumentNullException(nameof(location)),
                sunEvent,
                offset,
                notBefore,
                notAfter);
        }

        /// <summary>False when the sun does not rise or set this day, near the poles.</summary>
        /// <param name="shift">Random shift in minutes. The limits have the last word.</param>
        public bool TryGetLocal(DateTime day, int shift, HouseTimeZone zone, out DateTime local)
        {
            local = day.AddMinutes(_minutes + shift);

            if (_location == null)
            {
                return true;
            }

            if (!SunCalculator.TryFind(day, _location, _sunEvent, out DateTime utc))
            {
                return false;
            }

            local = zone.ToLocal(utc).AddMinutes(_minutes + shift);
            DateTime earliest = day.AddMinutes(_notBefore);
            DateTime latest = day.AddMinutes(_notAfter);

            if (local < earliest)
            {
                local = earliest;
            }
            else if (local > latest)
            {
                local = latest;
            }

            return true;
        }

        private static bool IsMinuteOfDay(int minute)
        {
            return minute >= 0 && minute <= LastMinuteOfDay;
        }
    }
}
