using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class CalibrationTests
    {
        [TestMethod]
        public void Neutral_ChangesNothing()
        {
            for (int percent = Position.MinPercent; percent <= Position.MaxPercent; percent++)
            {
                Assert.AreEqual(percent, Calibration.Neutral.ToMotor(new Position(percent)).Percent);
                Assert.AreEqual(percent, Calibration.Neutral.ToActual(new Position(percent)).Percent);
            }
        }

        [TestMethod]
        public void MeasuredPoint_IsReachedExactly()
        {
            Calibration calibration = CreateCalibration(50, 33);

            Assert.AreEqual(33, calibration.ToMotor(new Position(50)).Percent);
            Assert.AreEqual(50, calibration.ToActual(new Position(33)).Percent);
        }

        [TestMethod]
        public void Bounds_StayAtBounds()
        {
            Calibration calibration = CreateCalibration(50, 33);

            Assert.AreEqual(0, calibration.ToMotor(Position.Closed).Percent);
            Assert.AreEqual(100, calibration.ToMotor(Position.Open).Percent);
        }

        [TestMethod]
        public void BetweenPoints_IsInterpolatedAndRounded()
        {
            Calibration calibration = CreateCalibration(50, 33);

            Assert.AreEqual(17, calibration.ToMotor(new Position(25)).Percent);
            Assert.AreEqual(67, calibration.ToMotor(new Position(75)).Percent);
        }

        [TestMethod]
        public void RoundTrip_StaysCloseAndDoesNotDrift()
        {
            Calibration calibration = CreateCalibration(50, 33);

            for (int percent = Position.MinPercent; percent <= Position.MaxPercent; percent++)
            {
                Position first = calibration.ToActual(calibration.ToMotor(new Position(percent)));
                Position second = calibration.ToActual(calibration.ToMotor(first));

                Assert.IsTrue(first.Percent >= percent - 1 && first.Percent <= percent + 1, percent.ToString());
                Assert.AreEqual(first.Percent, second.Percent, percent.ToString());
            }
        }

        [TestMethod]
        public void Constructor_RefusesPointsThatDoNotIncrease()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => CreateCalibration(0, 10));
            Assert.ThrowsException(typeof(ArgumentException), () => CreateCalibration(50, 100));
            Assert.ThrowsException(typeof(ArgumentException), () => new Calibration(new CalibrationPoint[]
            {
                new CalibrationPoint(new Position(60), new Position(40)),
                new CalibrationPoint(new Position(50), new Position(45)),
            }));
        }

        private static Calibration CreateCalibration(int actual, int motor)
        {
            return new Calibration(new CalibrationPoint[] { new CalibrationPoint(new Position(actual), new Position(motor)) });
        }
    }
}
