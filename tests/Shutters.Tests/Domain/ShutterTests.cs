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
            Shutter shutter = new(new DeviceId(1), "Volet salon");

            Assert.AreEqual("Volet salon", shutter.Name);
            Assert.AreEqual("", shutter.Description);
            Assert.IsNull(shutter.FavoritePosition);
            Assert.AreEqual(42, shutter.Calibration.ToMotor(new Position(42)).Percent);
        }

        /// <summary>This motor at 33 is really half open: both ways of the conversion use the calibration.</summary>
        [TestMethod]
        public void Position_IsConvertedByTheCalibration()
        {
            Shutter shutter = new(new DeviceId(1), "Volet", "", null, new Calibration([new(new Position(50), new Position(33))]));

            Assert.AreEqual(50, shutter.ToActual(new Position(33)).Percent);
            Assert.AreEqual(33, shutter.ToDevice(new Position(50)).Percent);
        }

        /// <summary>A shutter needs a name to be called by: empty or only spaces is refused.</summary>
        [TestMethod]
        public void Constructor_RefusesAnEmptyName()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new Shutter(new DeviceId(1), ""));
            Assert.ThrowsException(typeof(ArgumentException), () => new Shutter(new DeviceId(1), "  "));
        }
    }
}
