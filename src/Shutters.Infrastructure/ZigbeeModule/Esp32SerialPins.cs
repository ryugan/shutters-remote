using System;
using nanoFramework.Hardware.Esp32;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Not tested on hardware: the emulated chip accepts the pins but has none.</summary>
    public sealed class Esp32SerialPins : ISerialPins
    {
        public void Assign(SerialLinkOptions options)
        {
            Configuration.SetPinFunction(options.TransmitPin, GetTransmitFunction(options.PortName));
            Configuration.SetPinFunction(options.ReceivePin, GetReceiveFunction(options.PortName));
        }

        public static DeviceFunction GetTransmitFunction(string portName)
        {
            return IsThirdPort(portName) ? DeviceFunction.COM3_TX : DeviceFunction.COM2_TX;
        }

        public static DeviceFunction GetReceiveFunction(string portName)
        {
            return IsThirdPort(portName) ? DeviceFunction.COM3_RX : DeviceFunction.COM2_RX;
        }

        /// <summary>COM1 is refused: it is the console of the chip.</summary>
        private static bool IsThirdPort(string portName)
        {
            return portName switch
            {
                "COM2" => false,
                "COM3" => true,
                _ => throw new ArgumentException("Port série non pris en charge : " + portName + "."),
            };
        }
    }
}
