using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public interface IScheduleStateRepository
    {
        ScheduleState Load();

        /// <summary>Never throws: a schedule must leave even when the disk is full.</summary>
        void Save(ScheduleState state);
    }
}
