using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ShutterTests
    {
        [TestMethod]
        public void OptionalValues_HaveNeutralDefaults()
        {
            Shutter shutter = new Shutter(new ShutterId(1), "Volet salon");

            Assert.AreEqual("Volet salon", shutter.Name);
            Assert.AreEqual("", shutter.Description);
            Assert.IsNull(shutter.FavoritePosition);
            Assert.AreEqual(42, shutter.Calibration.ToMotor(new Position(42)).Percent);
        }

        [TestMethod]
        public void Constructor_RefusesAnEmptyName()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new Shutter(new ShutterId(1), ""));
            Assert.ThrowsException(typeof(ArgumentException), () => new Shutter(new ShutterId(1), "  "));
        }
    }
}
