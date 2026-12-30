using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Simulation;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Simulation
{
    [TestClass]
    public class SimulatedShutterBusTests
    {
        private static readonly ShutterId Id = new(1);

        /// <summary>
        /// Going down: the simulated shutter moves at a steady speed (100 % in 20 s, so 25 % in 5 s), then stops
        /// exactly at the requested position.
        /// </summary>
        [TestMethod]
        public void GoTo_FromEightyToThirty_StopsAtThirty()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 80);

            bus.GoTo(Id, new Position(30));
            AssertState(bus, 80, ShutterMovement.Closing);
            clock.AdvanceSeconds(5);
            AssertState(bus, 55, ShutterMovement.Closing);
            clock.AdvanceSeconds(60);
            AssertState(bus, 30, ShutterMovement.Stopped);
        }

        /// <summary>The same going up, where the direction must be reported as opening.</summary>
        [TestMethod]
        public void GoTo_FromThirtyToEighty_StopsAtEighty()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 30);

            bus.GoTo(Id, new Position(80));
            clock.AdvanceSeconds(5);
            AssertState(bus, 55, ShutterMovement.Opening);
            clock.AdvanceSeconds(60);
            AssertState(bus, 80, ShutterMovement.Stopped);
        }

        /// <summary>
        /// Open goes to 100 and close to 0, in the time the distance requires, then the shutter stops by itself.
        /// </summary>
        [TestMethod]
        public void OpenAndClose_ReachTheBounds()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 50);

            bus.Open(Id);
            clock.AdvanceSeconds(10);
            AssertState(bus, 100, ShutterMovement.Stopped);
            bus.Close(Id);
            clock.AdvanceSeconds(20);
            AssertState(bus, 0, ShutterMovement.Stopped);
        }

        /// <summary>The other durations in these tests rely on a full travel of 20 s.</summary>
        [TestMethod]
        public void DefaultFullTravelTime_IsTwentySeconds()
        {
            Assert.IsTrue(SimulationOptions.DefaultFullTravelTime == TimeSpan.FromSeconds(20));
        }

        /// <summary>Stopped after 8 s of opening, the shutter stays at 40 %, even a minute later.</summary>
        [TestMethod]
        public void Stop_WhileMoving_KeepsTheIntermediatePosition()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 0);

            bus.Open(Id);
            clock.AdvanceSeconds(8);
            bus.Stop(Id);
            AssertState(bus, 40, ShutterMovement.Stopped);
            clock.AdvanceSeconds(60);
            AssertState(bus, 40, ShutterMovement.Stopped);
        }

        /// <summary>
        /// A new order during a move replaces the first one, from the position reached so far. Orders are not queued.
        /// </summary>
        [TestMethod]
        public void NewOrder_WhileMoving_ReplacesThePreviousOne()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 0);

            bus.Open(Id);
            clock.AdvanceSeconds(10);
            bus.GoTo(Id, new Position(20));
            clock.AdvanceSeconds(2);
            AssertState(bus, 40, ShutterMovement.Closing);
            clock.AdvanceSeconds(60);
            AssertState(bus, 20, ShutterMovement.Stopped);
        }

        /// <summary>
        /// A move signals one start and one end, however many times the simulator is refreshed or read afterwards.
        /// </summary>
        [TestMethod]
        public void Move_SignalsTheStartAndTheEndOnlyOnce()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 80);
            StateChangeRecorder recorder = new(bus);

            bus.GoTo(Id, new Position(30));
            Assert.AreEqual(1, recorder.Count);
            Assert.IsTrue(recorder.Last!.Movement == ShutterMovement.Closing);

            clock.AdvanceSeconds(60);
            bus.Advance();
            bus.Advance();
            bus.ReadState(Id);
            Assert.AreEqual(2, recorder.Count);
            Assert.IsTrue(recorder.Last!.Movement == ShutterMovement.Stopped);
            Assert.AreEqual(30, recorder.Last!.Position.Percent);
        }

        /// <summary>Asking for the position the shutter is already at starts no move and signals nothing.</summary>
        [TestMethod]
        public void GoTo_CurrentPosition_DoesNotMove()
        {
            SimulatedShutterBus bus = CreateBus(new FakeClock(), 30);
            StateChangeRecorder recorder = new(bus);

            bus.GoTo(Id, new Position(30));

            Assert.AreEqual(0, recorder.Count);
            AssertState(bus, 30, ShutterMovement.Stopped);
        }

        /// <summary>
        /// Asked, while moving, for the exact position it is crossing, the shutter stops there at once.
        /// </summary>
        [TestMethod]
        public void GoTo_PositionCrossedWhileMoving_StopsThere()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 80);
            StateChangeRecorder recorder = new(bus);

            bus.GoTo(Id, new Position(30));
            clock.AdvanceSeconds(6);
            bus.GoTo(Id, new Position(50));

            AssertState(bus, 50, ShutterMovement.Stopped);
            Assert.AreEqual(2, recorder.Count);
        }

        /// <summary>Stopping a shutter that does not move signals nothing. Stopping a moving one does.</summary>
        [TestMethod]
        public void Stop_SignalsOnlyARealStop()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 0);
            StateChangeRecorder recorder = new(bus);

            bus.Stop(Id);
            Assert.AreEqual(0, recorder.Count);
            bus.Open(Id);
            clock.AdvanceSeconds(5);
            bus.Stop(Id);
            Assert.AreEqual(2, recorder.Count);
        }

        /// <summary>
        /// The three buttons of the wall remote move the shutter without any order from the box, and each change is
        /// signalled to it.
        /// </summary>
        [TestMethod]
        public void WallRemote_MovesTheShutterAndSignalsIt()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 0);
            StateChangeRecorder recorder = new(bus);

            bus.PressWallRemote(Id, WallRemoteButton.Up);
            clock.AdvanceSeconds(10);
            bus.PressWallRemote(Id, WallRemoteButton.Stop);
            AssertState(bus, 50, ShutterMovement.Stopped);
            Assert.AreEqual(2, recorder.Count);

            bus.PressWallRemote(Id, WallRemoteButton.Down);
            clock.AdvanceSeconds(10);
            AssertState(bus, 0, ShutterMovement.Stopped);
            Assert.AreEqual(4, recorder.Count);
        }

        /// <summary>Out of reach, a shutter fails every order and every reading with the same exception.</summary>
        [TestMethod]
        public void UnreachableShutter_RefusesEveryCall()
        {
            SimulatedShutterBus bus = CreateBus(new FakeClock(), 50);

            bus.SetReachable(Id, false);

            Assert.ThrowsException(typeof(ShutterCommandException), () => bus.Open(Id));
            Assert.ThrowsException(typeof(ShutterCommandException), () => bus.Close(Id));
            Assert.ThrowsException(typeof(ShutterCommandException), () => bus.Stop(Id));
            Assert.ThrowsException(typeof(ShutterCommandException), () => bus.GoTo(Id, new Position(10)));
            Assert.ThrowsException(typeof(ShutterCommandException), () => bus.ReadState(Id));
        }

        /// <summary>
        /// Out of reach for the box only: the wall remote still moves the shutter, the box hears nothing, and finds the
        /// new position when the link is back.
        /// </summary>
        [TestMethod]
        public void UnreachableShutter_StillObeysTheWallRemoteSilently()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock, 0);
            StateChangeRecorder recorder = new(bus);

            bus.SetReachable(Id, false);
            bus.PressWallRemote(Id, WallRemoteButton.Up);
            clock.AdvanceSeconds(30);
            bus.Advance();
            bus.SetReachable(Id, true);

            AssertState(bus, 100, ShutterMovement.Stopped);
            Assert.AreEqual(0, recorder.Count);
        }

        private static SimulatedShutterBus CreateBus(FakeClock clock, int percent)
        {
            ShutterId[] ids = [Id];
            return new SimulatedShutterBus(clock, new SimulationOptions(ids, new Position(percent), TimeSpan.FromSeconds(20)));
        }

        private static void AssertState(SimulatedShutterBus bus, int percent, ShutterMovement movement)
        {
            ShutterState state = bus.ReadState(Id);
            Assert.AreEqual(percent, state.Position.Percent);
            Assert.AreEqual((int)movement, (int)state.Movement);
        }
    }
}
