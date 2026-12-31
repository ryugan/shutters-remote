using System;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The speed is the one of the protocol, always with 8 data bits, no parity and 1 stop bit.</summary>
    public sealed class SerialLinkOptions
    {
        private const int LastPin = 48;

        public SerialLinkOptions(string portName, int transmitPin, int receivePin, int baudRate = 115200)
        {
            if (transmitPin < 0 || transmitPin > LastPin || receivePin < 0 || receivePin > LastPin)
            {
                throw new ArgumentOutOfRangeException(nameof(transmitPin));
            }

            if (transmitPin == receivePin)
            {
                throw new ArgumentException("Une même broche ne peut pas émettre et recevoir.");
            }

            PortName = portName;
            TransmitPin = transmitPin;
            ReceivePin = receivePin;
            BaudRate = baudRate;
        }

        /// <summary>COM2 or COM3.</summary>
        public string PortName { get; }

        /// <summary>Connected to the receiving pin of the module.</summary>
        public int TransmitPin { get; }

        /// <summary>Connected to the transmitting pin of the module.</summary>
        public int ReceivePin { get; }

        public int BaudRate { get; }
    }
}
