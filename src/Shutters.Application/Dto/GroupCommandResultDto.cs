namespace Shutters.Application.Dto
{
    public sealed class GroupCommandResultDto
    {
        public GroupCommandResultDto(int requestedCount, ShutterFailureDto[] failures)
        {
            RequestedCount = requestedCount;
            Failures = failures;
        }

        public int RequestedCount { get; }

        public ShutterFailureDto[] Failures { get; }

        public bool IsComplete => Failures.Length == 0;
    }
}
