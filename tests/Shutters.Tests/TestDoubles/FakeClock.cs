using System;
using Shutters.Domain;

namespace Shutters.Tests.TestDoubles
{
    public class FakeClock : IClock
    {
        public DateTime UtcNow { get; private set; } = new DateTime(2027, 1, 1);

        public TimeSpan Uptime { get; private set; }

        /// <summary>Changes the date only, as when the device receives the time.</summary>
        /// <param name="text">Like "2027-03-28 02:30", in UTC.</param>
        public void Set(string text)
        {
            UtcNow = TestTime.At(text);
        }

        public void AdvanceSeconds(int seconds)
        {
            UtcNow = UtcNow.AddSeconds(seconds);
            Uptime += TimeSpan.FromSeconds(seconds);
        }
    }
}
