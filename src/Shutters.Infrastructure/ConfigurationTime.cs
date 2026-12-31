using System;

namespace Shutters.Infrastructure
{
    /// <summary>The only place where the times of the files become a TimeSpan, and back.</summary>
    public static class ConfigurationTime
    {
        /// <summary>Reads "07:30" and nothing else: "7:30" or "07:30:00" may hide a mistake.</summary>
        public static bool TryReadTimeOfDay(object? value, out TimeSpan time)
        {
            time = TimeSpan.Zero;

            if (value is not string text || text.Length != 5 || text[2] != ':')
            {
                return false;
            }

            foreach (char letter in text.Substring(0, 2) + text.Substring(3, 2))
            {
                if (letter < '0' || letter > '9')
                {
                    return false;
                }
            }

            int hour = int.Parse(text.Substring(0, 2));
            int minute = int.Parse(text.Substring(3, 2));

            if (hour > 23 || minute > 59)
            {
                return false;
            }

            time = new TimeSpan(hour, minute, 0);
            return true;
        }

        /// <summary>Reads a whole number of minutes, negative ones included.</summary>
        public static bool TryReadMinutes(object? value, out TimeSpan duration)
        {
            bool isRead = ConfigurationText.TryReadWholeNumber(value, out int minutes);
            duration = new TimeSpan(minutes * TimeSpan.TicksPerMinute);
            return isRead;
        }

        /// <summary>For the messages: the files count in minutes.</summary>
        public static string ToMinutes(TimeSpan duration)
        {
            return (duration.Ticks / TimeSpan.TicksPerMinute).ToString();
        }
    }
}
