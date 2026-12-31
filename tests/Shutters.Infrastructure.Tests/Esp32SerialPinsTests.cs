using System;
using nanoFramework.Hardware.Esp32;
using nanoFramework.TestFramework;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>The virtual device has no pins: only the choice of the functions can be tested here.</summary>
    [TestClass]
    public class Esp32SerialPinsTests
    {
        /// <summary>Transmit and receive must not be swapped, nor given to the other port.</summary>
        [TestMethod]
        public void EachPort_HasItsOwnFunctions()
        {
            Assert.IsTrue(DeviceFunction.COM2_TX == Esp32SerialPins.GetTransmitFunction("COM2"));
            Assert.IsTrue(DeviceFunction.COM2_RX == Esp32SerialPins.GetReceiveFunction("COM2"));
            Assert.IsTrue(DeviceFunction.COM3_TX == Esp32SerialPins.GetTransmitFunction("COM3"));
            Assert.IsTrue(DeviceFunction.COM3_RX == Esp32SerialPins.GetReceiveFunction("COM3"));
        }

        /// <summary>COM1 is the console of the chip, and COM4 does not exist on this one.</summary>
        [TestMethod]
        public void OtherPorts_AreRefused()
        {
            foreach (string port in new[] { "COM1", "COM4", "com2", "" })
            {
                Assert.ThrowsException(typeof(ArgumentException), () => Esp32SerialPins.GetTransmitFunction(port), port);
                Assert.ThrowsException(typeof(ArgumentException), () => Esp32SerialPins.GetReceiveFunction(port), port);
            }
        }
    }
}
