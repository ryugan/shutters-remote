using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ShutterStateTests
    {
        [TestMethod]
        public void At_KeepsPositionAndMovement()
        {
            ShutterState state = ShutterState.At(new Position(30), ShutterMovement.Closing);

            Assert.IsTrue(state.HasKnownPosition);
            Assert.AreEqual(30, state.Position.Percent);
            Assert.IsTrue(state.Movement == ShutterMovement.Closing);
        }

        [TestMethod]
        public void WithUnknownPosition_RefusesToGiveAPosition()
        {
            ShutterState state = ShutterState.WithUnknownPosition(ShutterMovement.Unknown);

            Assert.IsFalse(state.HasKnownPosition);
            Assert.ThrowsException(typeof(InvalidOperationException), () => { Position position = state.Position; });
        }
    }
}
