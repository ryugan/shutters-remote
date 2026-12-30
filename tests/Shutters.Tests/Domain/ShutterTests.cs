using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ShutterTests
    {
        /// <summary>
        /// With only an address and a name, a shutter has no favorite and a calibration that changes nothing.
        /// </summary>
        [TestMethod]
        public void OptionalValues_HaveNeutralDefaults()
        {
            Shutter shutter = new(new ShutterId(1), "Volet salon");

            Assert.AreEqual("Volet salon", shutter.Name);
            Assert.AreEqual("", shutter.Description);
            Assert.IsNull(shutter.FavoritePosition);
            Assert.AreEqual(42, shutter.Calibration.ToMotor(new Position(42)).Percent);
        }

        /// <summary>A shutter needs a name to be called by: empty or only spaces is refused.</summary>
        [TestMethod]
        public void Constructor_RefusesAnEmptyName()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new Shutter(new ShutterId(1), ""));
            Assert.ThrowsException(typeof(ArgumentException), () => new Shutter(new ShutterId(1), "  "));
        }
    }
}
