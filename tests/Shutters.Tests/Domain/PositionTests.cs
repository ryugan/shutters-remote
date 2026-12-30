using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class PositionTests
    {
        // 0 (closed) and 100 (open) are valid positions.
        [TestMethod]
        public void Constructor_AcceptsBounds()
        {
            Assert.AreEqual(0, new Position(0).Percent);
            Assert.AreEqual(100, new Position(100).Percent);
        }

        // Just below 0 and just above 100 are refused, so an impossible position never reaches a motor.
        [TestMethod]
        public void Constructor_RefusesValuesOutOfBounds()
        {
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(-1));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(101));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(int.MinValue));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(int.MaxValue));
        }

        // Two positions are equal when their percentages are, even if they are different objects.
        [TestMethod]
        public void Equals_ComparesPercent()
        {
            Assert.IsTrue(new Position(30).Equals(new Position(30)));
            Assert.IsFalse(new Position(30).Equals(new Position(31)));
            Assert.IsFalse(new Position(30).Equals(null));
            Assert.AreEqual(new Position(30).GetHashCode(), new Position(30).GetHashCode());
        }
    }
}
