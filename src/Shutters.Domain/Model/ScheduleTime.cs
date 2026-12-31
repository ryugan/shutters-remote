using System;

namespace Shutters.Domain.Model
{
    /// <summary>The time of a schedule on the clock of the house: fixed, or following the sun.</summary>
    public sealed class ScheduleTime
    {
        public static readonly TimeSpan LastMinuteOfDay = new(23, 59, 0);
        public static readonly TimeSpan MaxOffset = new(4, 0, 0);

        private readonly Location? _location;
        private readonly SunEvent _sunEvent;
        private readonly TimeSpan _time;
        private readonly TimeSpan _notBefore;
        private readonly TimeSpan _notAfter;

        private ScheduleTime(Location? location, SunEvent sunEvent, TimeSpan time, TimeSpan notBefore, TimeSpan notAfter)
        {
            _location = location;
            _sunEvent = sunEvent;
            _time = time;
            _notBefore = notBefore;
            _notAfter = notAfter;
        }

        public static ScheduleTime At(TimeSpan timeOfDay)
        {
            return IsTimeOfDay(timeOfDay)
                ? new ScheduleTime(null, SunEvent.Sunrise, timeOfDay, TimeSpan.Zero, LastMinuteOfDay)
                : throw new ArgumentOutOfRangeException(nameof(timeOfDay));
        }

        /// <param name="offset">After the event, or before it when negative.</param>
        /// <param name="notBefore">Time of the day. An earlier time is brought back to it, never cancelled.</param>
        /// <param name="notAfter">Time of the day. A later time is brought back to it, never cancelled.</param>
        public static ScheduleTime AtSun(
            SunEvent sunEvent,
            Location location,
            TimeSpan offset,
            TimeSpan notBefore,
            TimeSpan notAfter)
        {
            if (offset < -MaxOffset || offset > MaxOffset)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            if (!IsTimeOfDay(notBefore) || !IsTimeOfDay(notAfter) || notBefore > notAfter)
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
        /// <param name="shift">Random shift. The limits have the last word.</param>
        public bool TryGetLocal(DateTime day, TimeSpan shift, HouseTimeZone zone, out DateTime local)
        {
            local = day + _time + shift;

            if (_location == null)
            {
                return true;
            }

            if (!SunCalculator.TryFind(day, _location, _sunEvent, out DateTime utc))
            {
                return false;
            }

            local = zone.ToLocal(utc) + _time + shift;
            DateTime earliest = day + _notBefore;
            DateTime latest = day + _notAfter;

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

        private static bool IsTimeOfDay(TimeSpan time)
        {
            return time >= TimeSpan.Zero && time <= LastMinuteOfDay;
        }
    }
}
