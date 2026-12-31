using System;

namespace Shutters.Application
{
    /// <summary>To be set with real shutters: the silence must last longer than a full travel.</summary>
    public sealed class MoveWatchOptions
    {
        public MoveWatchOptions()
            : this(new TimeSpan(0, 1, 0), 5000)
        {
        }

        public MoveWatchOptions(TimeSpan silence, int period)
        {
            Silence = silence;
            Period = period;
        }

        /// <summary>Time given to a shutter to reach its position before it is asked.</summary>
        public TimeSpan Silence { get; }

        /// <summary>Milliseconds between two checks, as the wait of the system expects.</summary>
        public int Period { get; }
    }
}
