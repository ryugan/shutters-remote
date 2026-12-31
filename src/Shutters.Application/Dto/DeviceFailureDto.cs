using Shutters.Domain.Model;

namespace Shutters.Application.Dto
{
    public sealed class DeviceFailureDto
    {
        public DeviceFailureDto(Device device, ErrorCode code)
        {
            Device = device;
            Code = code;
        }

        public Device Device { get; }

        public ErrorCode Code { get; }
    }
}
