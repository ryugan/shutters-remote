using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterCommandException : ShutterErrorException
    {
        public ShutterCommandException(ErrorCode code, ShutterId shutterId)
            : base(code, shutterId.ToString(), "Commande du volet " + shutterId.ToString() + " en échec, code " + ((int)code).ToString() + ".")
        {
            ShutterId = shutterId;
        }

        public ShutterId ShutterId { get; }
    }
}
