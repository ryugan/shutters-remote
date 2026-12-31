namespace Shutters.Infrastructure
{
    /// <summary>Measures what the program uses of the chip.</summary>
    public interface IResourceMeter
    {
        /// <summary>The processor since the previous call, and the worst memory since the start.</summary>
        ResourceUsage Take();
    }
}
