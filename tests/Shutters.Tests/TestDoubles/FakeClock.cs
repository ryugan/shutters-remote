using System;
using Shutters.Domain;

namespace Shutters.Tests.TestDoubles
{
    public class FakeClock : IClock
    {
        public DateTime UtcNow { get; private set; } = new DateTime(2027, 1, 1);

        public void AdvanceSeconds(int seconds)
        {
            UtcNow = UtcNow.AddSeconds(seconds);
        }
    }
}
