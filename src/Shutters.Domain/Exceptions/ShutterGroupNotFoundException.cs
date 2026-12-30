using System;

namespace Shutters.Domain.Exceptions
{
    public class ShutterGroupNotFoundException : Exception
    {
        public ShutterGroupNotFoundException(string name)
            : base("Le groupe « " + name + " » n'est pas configuré.")
        {
        }
    }
}
