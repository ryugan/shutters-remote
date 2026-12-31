using System;
using System.Diagnostics;
using Shutters.Domain;

namespace Shutters.Infrastructure
{
    public class SystemClock : IClock
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        public DateTime UtcNow => DateTime.UtcNow;

        public TimeSpan Uptime => _stopwatch.Elapsed;
    }
}
