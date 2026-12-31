using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;

namespace Shutters.VirtualChip
{
    /// <summary>Shows the messages and keeps them, to check what the user would read.</summary>
    internal sealed class KeepingDisplay : IStatusDisplay
    {
        private readonly DebugStatusDisplay _console = new(new SystemClock());
        private string _messages = "";

        public bool ShowsDetails
        {
            get => _console.ShowsDetails;
            set => _console.ShowsDetails = value;
        }

        public void ShowMessage(LogLevel level, string source, string message)
        {
            _messages += message + "\n";
            _console.ShowMessage(level, source, message);
        }

        public bool Has(string text)
        {
            return _messages.IndexOf(text) >= 0;
        }
    }
}
