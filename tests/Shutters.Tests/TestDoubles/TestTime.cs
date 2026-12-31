using System;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Writes dates that can be read at a glance in the tests.</summary>
    public static class TestTime
    {
        /// <param name="text">Like "2027-03-28 02:30".</param>
        public static DateTime At(string text)
        {
            return new DateTime(
                int.Parse(text.Substring(0, 4)),
                int.Parse(text.Substring(5, 2)),
                int.Parse(text.Substring(8, 2)),
                int.Parse(text.Substring(11, 2)),
                int.Parse(text.Substring(14, 2)),
                0);
        }

        /// <param name="text">Like "07:30".</param>
        public static TimeSpan OfDay(string text)
        {
            return new TimeSpan(int.Parse(text.Substring(0, 2)), int.Parse(text.Substring(3, 2)), 0);
        }
    }
}
