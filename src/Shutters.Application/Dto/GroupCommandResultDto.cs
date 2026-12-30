using Shutters.Domain.Model;

namespace Shutters.Application.Dto
{
    public sealed class GroupCommandResultDto
    {
        public GroupCommandResultDto(int requestedCount, Shutter[] failedShutters)
        {
            RequestedCount = requestedCount;
            FailedShutters = failedShutters;
        }

        public int RequestedCount { get; }

        /// <summary>Shutters out of reach, or with an unknown position when the order depends on it.</summary>
        public Shutter[] FailedShutters { get; }

        public bool IsComplete => FailedShutters.Length == 0;
    }
}
