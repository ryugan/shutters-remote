using System;
using nanoFramework.TestFramework;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>
    /// The virtual device has no serial port: only the failures can be tested here. The bytes exchanged, the speed
    /// and the pins are not tested on hardware.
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
            SerialByteLink link = new(new SerialLinkOptions("COM2"));

            Assert.ThrowsException(typeof(NotImplementedException), () => link.Read(new byte[1]));
            Assert.ThrowsException(typeof(NotImplementedException), () => link.Write(new byte[1]));
            Assert.ThrowsException(typeof(NotImplementedException), () => link.Read(new byte[1]));
        }
    }
}
