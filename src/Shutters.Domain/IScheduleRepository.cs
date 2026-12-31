using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public interface IScheduleRepository
    {
        Schedule[] GetAll();
    }
}
