namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The wire to the Zigbee module. Read and Write are called by different threads.</summary>
    public interface IByteLink
    {
        void Write(byte[] data);

        /// <summary>Forgets what was received. The next call opens the link again.</summary>
        void Close();

        /// <summary>Waits a short time for data, then returns the number of bytes received, possibly 0.</summary>
        int Read(byte[] buffer);
    }
}
