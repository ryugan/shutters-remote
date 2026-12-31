using System;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Remembers the pins asked for, and can refuse them.</summary>
    public class RecordingSerialPins : ISerialPins
    {
        /// <summary>"COM2 2 1, " for each call: port, transmit pin, receive pin.</summary>
        public string Calls { get; private set; } = "";

        public Exception? Failure { get; set; }

        public void Assign(SerialLinkOptions options)
        {
            Calls += options.PortName + " " + options.TransmitPin.ToString() + " " + options.ReceivePin.ToString() + ", ";

            if (Failure != null)
            {
                throw Failure;
            }
        }
    }
}
