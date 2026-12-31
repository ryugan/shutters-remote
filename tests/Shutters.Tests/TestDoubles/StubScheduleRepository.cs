using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StubScheduleRepository : IScheduleRepository
    {
        private readonly Schedule[] _schedules;

        public StubScheduleRepository(Schedule[] schedules)
        {
            _schedules = schedules;
        }

        public int ReadCount { get; private set; }

        public Schedule[] GetAll()
        {
            ReadCount++;
            return _schedules;
        }
    }
}
