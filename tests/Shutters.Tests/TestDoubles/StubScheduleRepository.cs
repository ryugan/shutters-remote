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

        public Schedule[] GetAll()
        {
            return _schedules;
        }
    }
}
