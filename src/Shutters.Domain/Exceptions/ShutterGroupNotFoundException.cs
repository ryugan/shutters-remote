using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterGroupNotFoundException : ShutterErrorException
    {
        public ShutterGroupNotFoundException(string name)
            : base(ErrorCode.GroupNotFound, name, "Le groupe « " + name + " » n'est pas configuré.")
        {
        }
    }
}
