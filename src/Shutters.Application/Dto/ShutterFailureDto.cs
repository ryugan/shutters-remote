using Shutters.Domain.Model;

namespace Shutters.Application.Dto
{
    public sealed class ShutterFailureDto
    {
        public ShutterFailureDto(Shutter shutter, ErrorCode code)
        {
            Shutter = shutter;
            Code = code;
        }

        public Shutter Shutter { get; }

        public ErrorCode Code { get; }
    }
}
