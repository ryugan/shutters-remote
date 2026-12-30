using System.Diagnostics;
using Shutters.Domain;

namespace Shutters.Infrastructure
{
    /// <summary>Writes to the debug console: the device has no screen.</summary>
    public class DebugStatusDisplay : IStatusDisplay
    {
        public void ShowMessage(string message)
        {
            Debug.WriteLine(message);
        }
    }
}
