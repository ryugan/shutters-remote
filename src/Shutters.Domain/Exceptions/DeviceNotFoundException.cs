using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class DeviceNotFoundException : DeviceErrorException
    {
        public DeviceNotFoundException(DeviceId deviceId)
            : base(ErrorCode.DeviceNotFound, deviceId.ToString(), "L'appareil " + deviceId.ToString() + " n'est pas configuré.")
        {
        }
    }
}
