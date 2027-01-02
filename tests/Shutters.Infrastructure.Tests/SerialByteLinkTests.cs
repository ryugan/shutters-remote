using System;
using nanoFramework.TestFramework;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>
    /// The virtual device has no serial port: only the pins asked for and the failures can be tested here. The bytes
    /// received are in <see cref="SerialBufferTests"/>, and the real port is checked on the emulated chip. Nothing is tested on hardware. nanoFramework refuses a second link
    /// on the same port, so each test has its own.
    /// </summary>
    [TestClass]
    public class SerialByteLinkTests
    {
        /// <summary>
        /// A port that cannot open says so at each call, and each call tries to open it again. NotImplementedException
        /// comes from the virtual device: another type would mean that the first failure prevents the next tries.
        /// </summary>
        [TestMethod]
        public void PortThatCannotOpen_FailsAtEachCallAndIsTriedAgain()
        {
            SerialByteLink link = CreateLink("COM2", new RecordingSerialPins());

            Assert.ThrowsException(typeof(NotImplementedException), () => link.Read(new byte[1]));
            Assert.ThrowsException(typeof(NotImplementedException), () => link.Write(new byte[1]));
            Assert.ThrowsException(typeof(NotImplementedException), () => link.Read(new byte[1]));
        }

        /// <summary>
        /// Without its pins, nanoFramework opens COM2 on pin 0 for both directions and nothing says so. They are
        /// asked for at the first call, not when the link is created, and again at each opening.
        /// </summary>
        [TestMethod]
        public void Pins_AreAssignedAtEachOpening()
        {
            RecordingSerialPins pins = new();
            SerialByteLink link = CreateLink("COM3", pins);
            Assert.AreEqual("", pins.Calls);

            Assert.ThrowsException(typeof(NotImplementedException), () => link.Read(new byte[1]));
            Assert.AreEqual("COM3 2 1, ", pins.Calls);

            Assert.ThrowsException(typeof(NotImplementedException), () => link.Write(new byte[1]));
            Assert.AreEqual("COM3 2 1, COM3 2 1, ", pins.Calls);
        }

        /// <summary>The pins come before the port: when they are refused, their error comes out and the port stays closed.</summary>
        [TestMethod]
        public void RefusedPins_PreventTheOpening()
        {
            RecordingSerialPins pins = new() { Failure = new ArgumentException("broche refusée") };
            SerialByteLink link = CreateLink("COM1", pins);

            Assert.ThrowsException(typeof(ArgumentException), () => link.Write(new byte[1]));
            Assert.ThrowsException(typeof(ArgumentException), () => link.Read(new byte[1]));
        }

        /// <summary>One pin for both directions is the silent fault of nanoFramework by default: refused at once.</summary>
        [TestMethod]
        public void SamePinForBothDirections_IsRefused()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new SerialLinkOptions("COM2", 0, 0));
            Assert.ThrowsException(typeof(ArgumentException), () => new SerialLinkOptions("COM2", 2, 2));
        }

        /// <summary>The ESP32-S3 has pins 0 to 48. Both ends are accepted, on both sides.</summary>
        [TestMethod]
        public void PinsOutsideTheChip_AreRefused()
        {
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new SerialLinkOptions("COM2", -1, 1));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new SerialLinkOptions("COM2", 2, 49));

            Assert.AreEqual(48, new SerialLinkOptions("COM2", 48, 0).TransmitPin);
            Assert.AreEqual(48, new SerialLinkOptions("COM2", 0, 48).ReceivePin);
        }

        private static SerialByteLink CreateLink(string portName, RecordingSerialPins pins)
        {
            SerialLinkOptions options = new(portName, 2, 1);

            return new SerialByteLink(new NativeSerialPort(options), options, pins);
        }
    }
}
