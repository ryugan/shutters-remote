namespace Shutters.Infrastructure
{
    /// <summary>What the program uses of the chip. Sizes are in bytes.</summary>
    public sealed class ResourceUsage
    {
        public ResourceUsage(uint freeAtStart, uint leastFree, long diskBytes, int averageLoad, int peakLoad, long longestDelay)
        {
            FreeAtStart = freeAtStart;
            LeastFree = leastFree;
            DiskBytes = diskBytes;
            AverageLoad = averageLoad;
            PeakLoad = peakLoad;
            LongestDelay = longestDelay;
        }

        public uint FreeAtStart { get; }

        public uint LeastFree { get; }

        public uint PeakMemory => FreeAtStart - LeastFree;

        public long DiskBytes { get; }

        /// <summary>Percentage of the processor.</summary>
        public int AverageLoad { get; }

        /// <summary>Percentage of the processor, over a quarter of a second.</summary>
        public int PeakLoad { get; }

        /// <summary>Milliseconds that an urgent thread had to wait, beyond what it asked for.</summary>
        public long LongestDelay { get; }
    }
}
