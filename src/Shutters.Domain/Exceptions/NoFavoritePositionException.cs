using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class NoFavoritePositionException : DeviceErrorException
    {
        public NoFavoritePositionException(Device device)
            : base(ErrorCode.NoFavoritePosition, device.Name, "L'appareil « " + device.Name + " » n'a pas de position favorite.")
        {
        }
    }
}
