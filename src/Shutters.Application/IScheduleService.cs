using Shutters.Application.Dto;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    public interface IScheduleService
    {
        /// <summary>False until the device has received the time: nothing leaves before that.</summary>
        bool IsTimeKnown { get; }

        bool IsSuspended { get; }

        /// <summary>True when the house is empty: the schedules of the absence replace those of the presence.</summary>
        bool IsAway { get; }

        /// <summary>Stops every schedule, or starts them again. What was due in between is lost. Kept after a restart.</summary>
        void SetSuspended(bool isSuspended);

        /// <summary>Kept after a restart.</summary>
        void SetAway(bool isAway);

        /// <summary>
        /// The active schedules that left since the previous call, the oldest first, then in the order of the file.
        /// Each departure is given once.
        /// </summary>
        Schedule[] TakeDue();

        /// <summary>Null when nothing is planned, when the schedules are suspended, or when the time is unknown.</summary>
        NextDepartureDto? FindNext();
    }
}
