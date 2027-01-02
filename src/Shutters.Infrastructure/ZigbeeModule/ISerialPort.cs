namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>What the link uses of a serial port, so that a test can replace it by one with the faults of the real one.</summary>
    public interface ISerialPort
    {
        bool IsOpen { get; }

        int BytesToRead { get; }

        void Open();

        /// <summary>Also drops what was received and not read.</summary>
        void Close();

        /// <summary>Ask only for what is there: the port waits for all the bytes asked, or throws.</summary>
        int Read(byte[] buffer, int count);

        void Write(byte[] data);
    }
}
