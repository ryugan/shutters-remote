using System;
using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterNotFoundException : Exception
    {
        public ShutterNotFoundException(ShutterId shutterId)
            : base("Le volet " + shutterId.ToString() + " n'est pas configuré.")
        {
            ShutterId = shutterId;
        }

        public ShutterId ShutterId { get; }
    }
}
