using System;
using Shutters.Domain;

namespace Shutters.Tests.TestDoubles
{
    public class RecordingStatusDisplay : IStatusDisplay
    {
        /// <summary>When set, the next message throws, like a bug in the middle of the program.</summary>
        public bool ThrowsOnNextMessage { get; set; }

        public int Count { get; private set; }

        public string LastMessage { get; private set; } = "";

        public string AllMessages { get; private set; } = "";

        public void ShowMessage(string message)
        {
            if (ThrowsOnNextMessage)
            {
                ThrowsOnNextMessage = false;
                throw new InvalidOperationException("bogue");
            }

            Count++;
            LastMessage = message;
            AllMessages += message + "\n";
        }
    }
}
