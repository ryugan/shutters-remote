using System;

namespace Shutters.Domain.Model
{
    /// <summary>What the box must remember about the schedules after a power cut.</summary>
    public sealed class ScheduleState
    {
        /// <param name="lastCheck">In UTC. The smallest date when nothing was ever checked.</param>
        public ScheduleState(bool isSuspended, bool isAway, DateTime lastCheck)
        {
            IsSuspended = isSuspended;
            IsAway = isAway;
            LastCheck = lastCheck;
        }

        public bool IsSuspended { get; }

        public bool IsAway { get; }

        public DateTime LastCheck { get; }
    }
}
