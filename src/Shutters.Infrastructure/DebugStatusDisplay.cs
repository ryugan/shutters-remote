using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Writes to the console, with the time of each line: the device has no screen. "Console" and not "Debug", whose
    /// lines disappear from a Release build.
    /// </summary>
    public class DebugStatusDisplay : IStatusDisplay
    {
        private readonly IClock _clock;

        public DebugStatusDisplay(IClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public bool ShowsDetails { get; set; }

        public void ShowMessage(LogLevel level, string source, string message)
        {
            if (level == LogLevel.Debug && !ShowsDetails)
            {
                return;
            }

            Write(TraceLine.Format(_clock.Uptime, _clock.UtcNow, level, source, message));
        }

        protected virtual void Write(string line)
        {
            Console.WriteLine(line);
        }
    }
}
