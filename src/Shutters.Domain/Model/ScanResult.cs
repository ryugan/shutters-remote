namespace Shutters.Domain.Model
{
    /// <summary>What a search of the network found.</summary>
    public class ScanResult
    {
        public ScanResult(FoundDevice[] devices, bool isComplete)
        {
            Devices = devices;
            IsComplete = isComplete;
        }

        public FoundDevice[] Devices { get; }

        /// <summary>When false, a device that is not in the list may still be on the network.</summary>
        public bool IsComplete { get; }
    }
}
