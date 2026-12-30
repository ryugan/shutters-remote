using System;
using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    /// <summary>An expected failure. Its message is for the console, its code is for the user.</summary>
    public abstract class ShutterErrorException : Exception
    {
        protected ShutterErrorException(ErrorCode code, string subject, string message)
            : base(message)
        {
            Code = code;
            Subject = subject;
        }

        public ErrorCode Code { get; }

        /// <summary>Name or address of what failed.</summary>
        public string Subject { get; }
    }
}
