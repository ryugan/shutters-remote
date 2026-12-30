using System;
using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterPositionUnknownException : Exception
    {
        public ShutterPositionUnknownException(Shutter shutter)
            : base("La position du volet « " + shutter.Name + " » est inconnue.")
        {
        }
    }
}
