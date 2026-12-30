using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class PositionTests
    {
        /// <summary>0 (closed) and 100 (open) are valid positions.</summary>
        [TestMethod]
        public void Constructor_AcceptsBounds()
        {
            Assert.AreEqual(0, new Position(0).Percent);
            Assert.AreEqual(100, new Position(100).Percent);
        }

        /// <summary>
        /// Just below 0 and just above 100 are refused, so an impossible position never reaches a motor.
        /// </summary>
        [TestMethod]
        public void Constructor_RefusesValuesOutOfBounds()
        {
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(-1));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(101));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(int.MinValue));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Position(int.MaxValue));
        }

        /// <summary>
        /// Someone who asks for -10 % wants it closed, and someone who asks for 200 % wants it open. The constructor
        /// stays strict, because a motor that answers 255 means "unknown", not "open".
        /// </summary>
        [TestMethod]
        public void FromRequest_StopsAtTheBounds()
        {
            Assert.AreEqual(0, Position.FromRequest(-10).Percent);
            Assert.AreEqual(0, Position.FromRequest(int.MinValue).Percent);
            Assert.AreEqual(0, Position.FromRequest(0).Percent);
            Assert.AreEqual(42, Position.FromRequest(42).Percent);
            Assert.AreEqual(100, Position.FromRequest(100).Percent);
            Assert.AreEqual(100, Position.FromRequest(200).Percent);
            Assert.AreEqual(100, Position.FromRequest(int.MaxValue).Percent);
        }

        /// <summary>
        /// "Raise by 20" from 30 gives 50, and "lower by 20" gives 10. Past the end, the shutter simply stops there:
        /// raising by 30 from 80 opens fully, it does not ask for 110.
        /// </summary>
        [TestMethod]
        public void RaiseAndLower_StopAtTheBounds()
        {
            Assert.AreEqual(50, new Position(30).Raise(new MoveStep(20)).Percent);
            Assert.AreEqual(10, new Position(30).Lower(new MoveStep(20)).Percent);
            Assert.AreEqual(100, new Position(80).Raise(new MoveStep(30)).Percent);
            Assert.AreEqual(0, new Position(20).Lower(new MoveStep(30)).Percent);
            Assert.AreEqual(100, Position.Closed.Raise(new MoveStep(100)).Percent);
        }

        /// <summary>
        /// Zero would do nothing, and "raise by -10" would secretly lower: both are refused. More than 100 is a full
        /// travel, so it counts as 100.
        /// </summary>
        [TestMethod]
        public void MoveStep_IsAtLeastOneAndAtMostAFullTravel()
        {
            Assert.AreEqual(1, new MoveStep(1).Percent);
            Assert.AreEqual(100, new MoveStep(100).Percent);
            Assert.AreEqual(100, new MoveStep(200).Percent);
            Assert.AreEqual(100, new MoveStep(int.MaxValue).Percent);
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new MoveStep(0));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new MoveStep(-10));
        }

        /// <summary>Two positions are equal when their percentages are, even if they are different objects.</summary>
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
