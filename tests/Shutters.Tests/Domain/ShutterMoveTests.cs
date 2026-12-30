using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ShutterMoveTests
    {
        private static readonly DateTime Start = new(2027, 1, 1);

        /// <summary>The normal end of a move, exact or a few points away as a motor can stop. No alert.</summary>
        [TestMethod]
        public void StoppedAtTheTarget_HasArrived()
        {
            AssertResult(ShutterMoveResult.Arrived, 100, 0, 0, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.Arrived, 100, 0, 5, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.Arrived, 0, 50, 45, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.Arrived, 0, 50, 55, ShutterMovement.Stopped);
        }

        /// <summary>
        /// Something in the way, such as a toy, or a fault during the move. In both directions, just outside the
        /// tolerance included.
        /// </summary>
        [TestMethod]
        public void StoppedOnTheWay_IsStoppedEarly()
        {
            AssertResult(ShutterMoveResult.StoppedEarly, 100, 0, 40, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.StoppedEarly, 0, 100, 40, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.StoppedEarly, 100, 0, 6, ShutterMovement.Stopped);
        }

        /// <summary>
        /// The motor accepted the order but the shutter is still where it was, a few points away included: it is really
        /// stuck, which does not call for the same advice as an obstacle on the way.
        /// </summary>
        [TestMethod]
        public void StillAtTheStart_NeverMoved()
        {
            AssertResult(ShutterMoveResult.NeverMoved, 100, 0, 100, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.NeverMoved, 100, 0, 95, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.StoppedEarly, 100, 0, 94, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.NeverMoved, 0, 100, 0, ShutterMovement.Stopped);
        }

        /// <summary>While it moves towards the target, or when the movement is not known yet, there is nothing to say.</summary>
        [TestMethod]
        public void MovingToTheTarget_IsInProgress()
        {
            AssertResult(ShutterMoveResult.InProgress, 100, 0, 40, ShutterMovement.Closing);
            AssertResult(ShutterMoveResult.InProgress, 0, 100, 40, ShutterMovement.Opening);
            AssertResult(ShutterMoveResult.InProgress, 100, 0, 40, ShutterMovement.Unknown);
        }

        /// <summary>
        /// Someone used the wall remote: the shutter goes the other way, or past the target. The order no longer
        /// counts, and must not give an alert later.
        /// </summary>
        [TestMethod]
        public void MovingAwayFromTheTarget_IsAbandoned()
        {
            AssertResult(ShutterMoveResult.Abandoned, 100, 0, 40, ShutterMovement.Opening);
            AssertResult(ShutterMoveResult.Abandoned, 0, 100, 40, ShutterMovement.Closing);
            AssertResult(ShutterMoveResult.Abandoned, 100, 33, 20, ShutterMovement.Closing);
        }

        /// <summary>
        /// Stopped where the order could not lead, past the target or behind the start: someone else moved it.
        /// </summary>
        [TestMethod]
        public void StoppedOffTheWay_IsAbandoned()
        {
            AssertResult(ShutterMoveResult.Abandoned, 100, 33, 0, ShutterMovement.Stopped);
            AssertResult(ShutterMoveResult.Abandoned, 50, 0, 80, ShutterMovement.Stopped);
        }

        /// <summary>Without a known position, before or during the move, nothing false is said.</summary>
        [TestMethod]
        public void UnknownPositions_AreHandled()
        {
            ShutterMove unknownStart = new(null, Position.Closed, Start);
            ShutterMove move = new(Position.Open, Position.Closed, Start);

            Assert.IsTrue(unknownStart.Check(At(40, ShutterMovement.Stopped), Start) == ShutterMoveResult.StoppedEarly);
            Assert.IsTrue(
                move.Check(ShutterState.WithUnknownPosition(ShutterMovement.Stopped), Start) == ShutterMoveResult.InProgress);
        }

        /// <summary>
        /// The box lost the shutter for hours, and finds it stopped elsewhere: an old order explains nothing. A clock
        /// set back is treated the same way.
        /// </summary>
        [TestMethod]
        public void OldOrder_IsAbandoned()
        {
            ShutterMove move = new(Position.Open, Position.Closed, Start);
            ShutterState stopped = At(40, ShutterMovement.Stopped);

            Assert.IsTrue(move.Check(stopped, Start.AddSeconds(180)) == ShutterMoveResult.StoppedEarly);
            Assert.IsTrue(move.Check(stopped, Start.AddSeconds(181)) == ShutterMoveResult.Abandoned);
            Assert.IsTrue(move.Check(stopped, Start.AddSeconds(-1)) == ShutterMoveResult.Abandoned);
        }

        private static ShutterState At(int percent, ShutterMovement movement)
        {
            return ShutterState.At(new Position(percent), movement);
        }

        private static void AssertResult(ShutterMoveResult expected, int start, int target, int current, ShutterMovement movement)
        {
            ShutterMove move = new(new Position(start), new Position(target), Start);
            ShutterMoveResult result = move.Check(At(current, movement), Start.AddSeconds(30));

            Assert.IsTrue(result == expected, start.ToString() + " -> " + target.ToString() + ", vu à " + current.ToString());
        }
    }
}
