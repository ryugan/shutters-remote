using System;

namespace Shutters.Domain
{
    /// <summary>
    /// Keeps a trace of what nobody expected, to understand it afterwards. A shutter that does not answer is not
    /// recorded here. No method throws.
    /// </summary>
    public interface IErrorLog
    {
        void RecordStart(string version);

        /// <summary>For a stop decided by the program. A power cut leaves no trace.</summary>
        void RecordStop(string reason);

        /// <summary>The origin says which part of the program was running.</summary>
        void Record(string origin, Exception error);

        /// <summary>Everything recorded, oldest first.</summary>
        string Read();
    }
}
