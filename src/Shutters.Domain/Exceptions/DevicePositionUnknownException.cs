using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class DevicePositionUnknownException : DeviceErrorException
    {
        public DevicePositionUnknownException(Device device)
            : base(ErrorCode.PositionUnknown, device.Name, "La position de l'appareil « " + device.Name + " » est inconnue.")
        {
        }
    }
}
