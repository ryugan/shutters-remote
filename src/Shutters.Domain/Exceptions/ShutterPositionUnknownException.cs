using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterPositionUnknownException : ShutterErrorException
    {
        public ShutterPositionUnknownException(Shutter shutter)
            : base(ErrorCode.PositionUnknown, shutter.Name, "La position du volet « " + shutter.Name + " » est inconnue.")
        {
        }
    }
}
