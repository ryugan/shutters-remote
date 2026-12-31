using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class LightTests
    {
        /// <summary>A light has nothing to calibrate: from off to full brightness, both ways change nothing.</summary>
        [TestMethod]
        public void Position_IsNeverConverted()
        {
            Light light = new(new DeviceId(1), "Lamp");

            for (int percent = Position.MinPercent; percent <= Position.MaxPercent; percent++)
            {
                Assert.AreEqual(percent, light.ToActual(new Position(percent)).Percent);
                Assert.AreEqual(percent, light.ToDevice(new Position(percent)).Percent);
            }
        }

        /// <summary>A light needs a name to be called by, like any device.</summary>
        [TestMethod]
        public void Constructor_RefusesAnEmptyName()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new Light(new DeviceId(1), " "));
        }
    }
}
