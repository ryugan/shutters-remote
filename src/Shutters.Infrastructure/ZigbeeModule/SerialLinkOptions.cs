namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The speed is the one of the protocol, always with 8 data bits, no parity and 1 stop bit.</summary>
    public sealed class SerialLinkOptions
    {
        public SerialLinkOptions(string portName, int baudRate = 115200)
        {
            PortName = portName;
            BaudRate = baudRate;
        }

        /// <summary>COM1, COM2... On an ESP32, its pins must be assigned before the first call to the link.</summary>
        public string PortName { get; }

        public int BaudRate { get; }
    }
}
