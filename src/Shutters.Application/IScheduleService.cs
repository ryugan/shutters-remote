using Shutters.Domain.Model;

namespace Shutters.Application
{
    public interface IScheduleService
    {
        /// <summary>False until the device has received the time: nothing leaves before that.</summary>
        bool IsTimeKnown { get; }

        /// <summary>
        /// The active schedules that left since the previous call, the oldest first, then in the order of the file.
        /// Each departure is given once.
        /// </summary>
        Schedule[] TakeDue();
    }
}
