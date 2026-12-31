using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class DeviceCommandException : DeviceErrorException
    {
        public DeviceCommandException(ErrorCode code, DeviceId deviceId)
            : base(code, deviceId.ToString(), "Commande de l'appareil " + deviceId.ToString() + " en échec, code " + ((int)code).ToString() + ".")
        {
            DeviceId = deviceId;
        }

        public DeviceId DeviceId { get; }
    }
}
