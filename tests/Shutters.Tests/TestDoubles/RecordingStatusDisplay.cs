using System;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class RecordingStatusDisplay : IStatusDisplay
    {
        /// <summary>When set, the next message throws, like a bug in the middle of the program.</summary>
        public bool ThrowsOnNextMessage { get; set; }

        public bool ShowsDetails { get; set; }

        public int Count { get; private set; }

        /// <summary>Like "3 NetworkCheck", with the number of the level, and without the details of the level "Debug".</summary>
        public string LastLevelAndSource { get; private set; } = "";

        /// <summary>Kept apart: they would hide what a test looks for.</summary>
        public string DebugMessages { get; private set; } = "";

        public string LastMessage { get; private set; } = "";

        public string AllMessages { get; private set; } = "";

        public void ShowMessage(LogLevel level, string source, string message)
        {
            if (level == LogLevel.Debug)
            {
                DebugMessages += source + " " + message + "\n";
                return;
            }

            if (ThrowsOnNextMessage)
            {
                ThrowsOnNextMessage = false;
                throw new InvalidOperationException("bogue");
            }

            Count++;
            LastLevelAndSource = ((int)level).ToString() + " " + source;
            LastMessage = message;
            AllMessages += message + "\n";
        }
    }
}
