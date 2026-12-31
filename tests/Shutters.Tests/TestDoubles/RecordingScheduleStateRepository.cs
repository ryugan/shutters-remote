using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>The disk of the box, which outlives a restart, with a count of the writes.</summary>
    public class RecordingScheduleStateRepository : IScheduleStateRepository
    {
        private ScheduleState _state = new(false, false, DateTime.MinValue);

        public int SaveCount { get; private set; }

        public ScheduleState Load()
        {
            return _state;
        }

        public void Save(ScheduleState state)
        {
            _state = state;
            SaveCount++;
        }
    }
}
