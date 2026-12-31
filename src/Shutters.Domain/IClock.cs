using System;

namespace Shutters.Domain
{
    public interface IClock
    {
        /// <summary>
        /// Jumps when the device receives the time: only for dates, never to measure how long something lasts.
        /// </summary>
        DateTime UtcNow { get; }

        /// <summary>Time since the start. It never jumps.</summary>
        TimeSpan Uptime { get; }
    }
}
