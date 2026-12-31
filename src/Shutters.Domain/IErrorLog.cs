using System;
using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>
    /// Keeps a trace of what nobody expected, to understand it afterwards. A device that does not answer is not
    /// recorded here. No method throws.
    /// </summary>
    public interface IErrorLog
    {
        void RecordStart(string version);

        /// <summary>For a stop decided by the program. A power cut leaves no trace.</summary>
        void RecordStop(LogLevel level, string reason);

        /// <summary>The source is the class that was running, written with "nameof".</summary>
        void Record(string source, Exception error);

        /// <summary>Everything recorded, oldest first.</summary>
        string Read();
    }
}
