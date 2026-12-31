using System;

namespace Shutters.Domain.Model
{
    /// <summary>
    /// Turns the UTC time of the device into the time on the wall of the house, and back. nanoFramework knows no time
    /// zone, so the rules are here.
    /// </summary>
    public sealed class HouseTimeZone
    {
        public static readonly HouseTimeZone Paris = new("Europe/Paris", 1, true);
        public static readonly HouseTimeZone Utc = new("UTC", 0, false);

        private static readonly HouseTimeZone[] All = [Paris, new("Europe/London", 0, true), Utc];

        private readonly int _winterHours;
        private readonly bool _hasSummerTime;

        private HouseTimeZone(string name, int winterHours, bool hasSummerTime)
        {
            Name = name;
            _winterHours = winterHours;
            _hasSummerTime = hasSummerTime;
        }

        public string Name { get; }

        public static HouseTimeZone? FindByName(string? name)
        {
            foreach (HouseTimeZone zone in All)
            {
                if (zone.Name == name)
                {
                    return zone;
                }
            }

            return null;
        }

        public DateTime ToLocal(DateTime utc)
        {
            return utc.AddHours(IsSummer(utc) ? _winterHours + 1 : _winterHours);
        }

        /// <summary>
        /// A time skipped in spring becomes the first one that exists. A time repeated in autumn is the first of the two.
        /// </summary>
        public DateTime ToUtc(DateTime local)
        {
            DateTime summer = local.AddHours(-_winterHours - 1);

            if (IsSummer(summer))
            {
                return summer;
            }

            DateTime winter = local.AddHours(-_winterHours);
            return IsSummer(winter) ? GetChange(local.Year, 3) : winter;
        }

        private bool IsSummer(DateTime utc)
        {
            return _hasSummerTime && utc >= GetChange(utc.Year, 3) && utc < GetChange(utc.Year, 10);
        }

        /// <summary>In Europe, every country changes at 01:00 UTC on the last Sunday of the month.</summary>
        private static DateTime GetChange(int year, int month)
        {
            DateTime lastDay = new(year, month, 31, 1, 0, 0);
            return lastDay.AddDays(-(int)lastDay.DayOfWeek);
        }
    }
}
