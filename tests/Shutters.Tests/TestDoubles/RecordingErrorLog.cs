using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Keeps the source and the message of each error: "source : message, ".</summary>
    public class RecordingErrorLog : IErrorLog
    {
        public string Errors { get; private set; } = "";

        public void RecordStart(string version)
        {
        }

        public void RecordStop(LogLevel level, string reason)
        {
        }

        public void Record(string source, Exception error)
        {
            Errors += source + " : " + error.Message + ", ";
        }

        public string Read()
        {
            return Errors;
        }
    }
}
