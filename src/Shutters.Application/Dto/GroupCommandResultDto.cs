using Shutters.Domain.Model;

namespace Shutters.Application.Dto
{
    public sealed class GroupCommandResultDto
    {
        public GroupCommandResultDto(int requestedCount, Shutter[] unreachableShutters)
        {
            RequestedCount = requestedCount;
            UnreachableShutters = unreachableShutters;
        }

        public int RequestedCount { get; }

        public Shutter[] UnreachableShutters { get; }

        public bool IsComplete => UnreachableShutters.Length == 0;
    }
}
