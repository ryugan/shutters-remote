using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class NoFavoritePositionException : ShutterErrorException
    {
        public NoFavoritePositionException(Shutter shutter)
            : base(ErrorCode.NoFavoritePosition, shutter.Name, "Le volet « " + shutter.Name + " » n'a pas de position favorite.")
        {
        }
    }
}
