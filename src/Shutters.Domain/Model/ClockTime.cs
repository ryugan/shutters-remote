using System;

namespace Shutters.Domain.Model
{
    /// <summary>The device has no battery: until it receives the time, its clock starts in the past.</summary>
    public static class ClockTime
    {
        private const int FirstPossibleYear = 2026;

        public static bool IsKnown(DateTime time)
        {
            return time.Year >= FirstPossibleYear;
        }
    }
}
