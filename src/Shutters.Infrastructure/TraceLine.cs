using System;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>One line for the console and the log: "[+12.345s 2027-01-01 06:30:05Z][ERROR][ScheduleWatch] : message".</summary>
    public static class TraceLine
    {
        /// <param name="source">Class that speaks.</param>
        public static string Format(TimeSpan elapsed, DateTime utcNow, LogLevel level, string source, string message)
        {
            return "[" + DescribeTime(elapsed, utcNow) + "][" + GetName(level) + "][" + source + "] : " + message;
        }

        private static string GetName(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Debug:
                    return "DEBUG";
                case LogLevel.Information:
                    return "INFORMATION";
                case LogLevel.Warning:
                    return "WARNING";
                case LogLevel.Error:
                    return "ERROR";
                default:
                    return "CRITICAL";
            }
        }

        /// <summary>
        /// The time since the start is always there: it never jumps, and it is all we have until the device receives
        /// the date.
        /// </summary>
        private static string DescribeTime(TimeSpan elapsed, DateTime utcNow)
        {
            long milliseconds = elapsed.Ticks / TimeSpan.TicksPerMillisecond;
            string stamp = "+" + (milliseconds / 1000).ToString() + "." + (milliseconds % 1000).ToString("D3") + "s";

            return ClockTime.IsKnown(utcNow) ? stamp + " " + utcNow.ToString("yyyy-MM-dd HH:mm:ss") + "Z" : stamp;
        }
    }
}
