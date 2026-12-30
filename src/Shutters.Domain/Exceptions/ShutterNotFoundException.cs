using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterNotFoundException : ShutterErrorException
    {
        public ShutterNotFoundException(ShutterId shutterId)
            : base(ErrorCode.ShutterNotFound, shutterId.ToString(), "Le volet " + shutterId.ToString() + " n'est pas configuré.")
        {
            ShutterId = shutterId;
        }

        public ShutterId ShutterId { get; }
    }
}
