using System;
using Shutters.Domain;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Keeps the origin and the message of each error: "origin : message, ".</summary>
    public class RecordingErrorLog : IErrorLog
    {
        public string Errors { get; private set; } = "";

        public void RecordStart(string version)
        {
        }

        public void RecordStop(string reason)
        {
        }

        public void Record(string origin, Exception error)
        {
            Errors += origin + " : " + error.Message + ", ";
        }

        public string Read()
        {
            return Errors;
        }
    }
}
