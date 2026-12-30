using Shutters.Domain;

namespace Shutters.Tests.TestDoubles
{
    public class RecordingStatusDisplay : IStatusDisplay
    {
        public int Count { get; private set; }

        public string LastMessage { get; private set; } = "";

        public string AllMessages { get; private set; } = "";

        public void ShowMessage(string message)
        {
            Count++;
            LastMessage = message;
            AllMessages += message + "\n";
        }
    }
}
