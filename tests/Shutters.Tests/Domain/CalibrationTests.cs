using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class CalibrationTests
    {
        /// <summary>
        /// Without any measure, the real opening and the motor position are the same, for every value.
        /// </summary>
        [TestMethod]
        public void Neutral_ChangesNothing()
        {
            for (int percent = Position.MinPercent; percent <= Position.MaxPercent; percent++)
            {
                Assert.AreEqual(percent, Calibration.Neutral.ToMotor(new Position(percent)).Percent);
                Assert.AreEqual(percent, Calibration.Neutral.ToActual(new Position(percent)).Percent);
            }
        }

        /// <summary>
        /// A point measured on the real shutter (really 50 % open when the motor says 33) is respected exactly, in both
        /// directions.
        /// </summary>
        [TestMethod]
        public void MeasuredPoint_IsReachedExactly()
        {
            Calibration calibration = CreateCalibration(50, 33);

            Assert.AreEqual(33, calibration.ToMotor(new Position(50)).Percent);
            Assert.AreEqual(50, calibration.ToActual(new Position(33)).Percent);
        }

        /// <summary>Whatever the calibration, fully closed and fully open stay fully closed and fully open.</summary>
        [TestMethod]
        public void Bounds_StayAtBounds()
        {
            Calibration calibration = CreateCalibration(50, 33);

            Assert.AreEqual(0, calibration.ToMotor(Position.Closed).Percent);
            Assert.AreEqual(100, calibration.ToMotor(Position.Open).Percent);
        }

        /// <summary>
        /// Between two points the value follows a straight line, rounded to the nearest integer: 16.5 gives 17, and
        /// 66.5 gives 67.
        /// </summary>
        [TestMethod]
        public void BetweenPoints_IsInterpolatedAndRounded()
        {
            Calibration calibration = CreateCalibration(50, 33);

            Assert.AreEqual(17, calibration.ToMotor(new Position(25)).Percent);
            Assert.AreEqual(67, calibration.ToMotor(new Position(75)).Percent);
        }

        /// <summary>
        /// Converting to the motor and back loses 1 % at most, and doing it again changes nothing more. Otherwise a
        /// shutter would creep at each order.
        /// </summary>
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

        /// <summary>
        /// A shutter that opens more cannot have a lower motor position: such measures are mistakes, and are refused.
        /// </summary>
        [TestMethod]
        public void Constructor_RefusesPointsThatDoNotIncrease()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => CreateCalibration(0, 10));
            Assert.ThrowsException(typeof(ArgumentException), () => CreateCalibration(50, 100));
            Assert.ThrowsException(typeof(ArgumentException), () => new Calibration(
            [
                new(new Position(60), new Position(40)),
                new(new Position(50), new Position(45)),
            ]));
        }

        private static Calibration CreateCalibration(int actual, int motor)
        {
            return new Calibration([new(new Position(actual), new Position(motor))]);
        }
    }
}
