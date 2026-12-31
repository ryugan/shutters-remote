namespace Shutters.Application.Dto
{
    public sealed class GroupCommandResultDto
    {
        public GroupCommandResultDto(int requestedCount, DeviceFailureDto[] failures)
        {
            RequestedCount = requestedCount;
            Failures = failures;
        }

        public int RequestedCount { get; }

        public DeviceFailureDto[] Failures { get; }

        public bool IsComplete => Failures.Length == 0;
    }
}
