using System;
using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ShutterUnreachableException : Exception
    {
        public ShutterUnreachableException(ShutterId shutterId)
            : base("Le volet " + shutterId.ToString() + " ne répond pas.")
        {
            ShutterId = shutterId;
        }

        public ShutterId ShutterId { get; }
    }
}
