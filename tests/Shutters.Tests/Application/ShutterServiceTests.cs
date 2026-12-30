using System;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Simulation;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    [TestClass]
    public class ShutterServiceTests
    {
        private static readonly ShutterId Id = new ShutterId(1);

        // Open, close and stop each send the matching order, to the right shutter.
        [TestMethod]
        public void Orders_AreSentToTheRequestedShutter()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            service.Open(Id);
            Assert.AreEqual("Open 1", bus.LastOrder);
            service.Close(Id);
            Assert.AreEqual("Close 1", bus.LastOrder);
            service.Stop(Id);
            Assert.AreEqual("Stop 1", bus.LastOrder);
        }

        // An order to a shutter that is not configured is refused before anything is sent.
        [TestMethod]
        public void UnknownShutter_IsRefusedWithoutAnyOrder()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);
            ShutterId unknownId = new ShutterId(99);

            Assert.ThrowsException(typeof(ShutterNotFoundException), () => service.Open(unknownId));
            Assert.ThrowsException(typeof(ShutterNotFoundException), () => service.Close(unknownId));
            Assert.ThrowsException(typeof(ShutterNotFoundException), () => service.Stop(unknownId));
            Assert.AreEqual(0, bus.OrderCount);
        }

        // The motor says 33, and this shutter is calibrated so that 33 means really half open. The caller must
        // see 50.
        [TestMethod]
        public void ReadState_ReturnsTheRealOpening()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);
            bus.State = ShutterState.At(new Position(33), ShutterMovement.Closing);

            ShutterState state = service.ReadState(Id);

            Assert.AreEqual(50, state.Position.Percent);
            Assert.IsTrue(state.Movement == ShutterMovement.Closing);
        }

        // When the motor does not know its position, the service says so instead of inventing one.
        [TestMethod]
        public void ReadState_KeepsAnUnknownPositionUnknown()
        {
            IShutterService service = CreateService(new RecordingShutterBus());

            Assert.IsFalse(service.ReadState(Id).HasKnownPosition);
        }

        // Asking for a real opening of 50 % sends 33 to the motor, following the calibration.
        [TestMethod]
        public void GoTo_SendsTheCalibratedPosition()
        {
            RecordingShutterBus bus = new RecordingShutterBus();

            CreateService(bus).GoTo(Id, new Position(50));

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        // The favorite is a real opening too, so it goes through the calibration like any other position.
        [TestMethod]
        public void GoToFavorite_SendsTheCalibratedFavoritePosition()
        {
            RecordingShutterBus bus = new RecordingShutterBus();

            CreateService(bus, new Position(50)).GoToFavorite(Id);

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        // Without a favorite position, the order is refused and the shutter does not move.
        [TestMethod]
        public void GoToFavorite_WithoutFavoritePosition_IsRefused()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            Assert.ThrowsException(typeof(NoFavoritePositionException), () => service.GoToFavorite(Id));
            Assert.AreEqual(0, bus.OrderCount);
        }

        // Asking a stopped shutter for the position it already shows must not move it. Checked for every motor
        // position, because the calibration rounds.
        [TestMethod]
        public void GoTo_ThePositionJustRead_SendsNothing()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            for (int percent = Position.MinPercent; percent <= Position.MaxPercent; percent++)
            {
                bus.State = ShutterState.At(new Position(percent), ShutterMovement.Stopped);
                service.GoTo(Id, service.ReadState(Id).Position);
            }

            Assert.AreEqual(0, bus.OrderCount);
        }

        // A moving shutter that passes the requested position still needs the order, otherwise it would go on.
        [TestMethod]
        public void GoTo_TheCurrentPositionWhileMoving_IsSent()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);
            bus.State = ShutterState.At(new Position(33), ShutterMovement.Closing);

            service.GoTo(Id, new Position(50));

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        // The motor says 33, which is really 50 % on this shutter. Raising by 25 aims at a real 75 %, which is
        // 67 for the motor. Lowering by 25 aims at 25 %, which is 17.
        [TestMethod]
        public void RaiseAndLower_StartFromTheRealOpening()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);
            bus.State = ShutterState.At(new Position(33), ShutterMovement.Stopped);

            service.Raise(Id, new MoveStep(25));
            Assert.AreEqual("GoTo 67 1", bus.LastOrder);
            service.Lower(Id, new MoveStep(25));
            Assert.AreEqual("GoTo 17 1", bus.LastOrder);
        }

        // Raising an open shutter or lowering a closed one has nothing to do, so no order leaves.
        [TestMethod]
        public void RaiseAndLower_AtTheEnd_SendNothing()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            bus.State = ShutterState.At(Position.Open, ShutterMovement.Stopped);
            service.Raise(Id, new MoveStep(10));
            bus.State = ShutterState.At(Position.Closed, ShutterMovement.Stopped);
            service.Lower(Id, new MoveStep(10));

            Assert.AreEqual(0, bus.OrderCount);
        }

        // "10 % more" means nothing without a starting point: the order is refused instead of guessed.
        [TestMethod]
        public void RaiseAndLower_FromAnUnknownPosition_AreRefused()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            Assert.ThrowsException(typeof(ShutterPositionUnknownException), () => service.Raise(Id, new MoveStep(10)));
            Assert.ThrowsException(typeof(ShutterPositionUnknownException), () => service.Lower(Id, new MoveStep(10)));
            Assert.AreEqual(0, bus.OrderCount);
        }

        // For all the shutters at once, an unknown position does not raise an error: the shutter is named in the
        // result, like one that does not answer.
        [TestMethod]
        public void RaiseAllAndLowerAll_ReportAShutterWithAnUnknownPosition()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            Assert.AreEqual("Salon", service.RaiseAll(new MoveStep(10)).Failures[0].Shutter.Name);
            Assert.AreEqual("Salon", service.LowerAll(new MoveStep(10)).Failures[0].Shutter.Name);
            Assert.AreEqual(0, bus.OrderCount);

            bus.State = ShutterState.At(new Position(33), ShutterMovement.Stopped);
            Assert.IsTrue(service.RaiseAll(new MoveStep(25)).IsComplete);
            Assert.AreEqual("GoTo 67 1", bus.LastOrder);
            Assert.IsTrue(service.LowerAll(new MoveStep(25)).IsComplete);
            Assert.AreEqual("GoTo 17 1", bus.LastOrder);
        }

        // At startup nothing is known yet: the last known state is "unknown", and asking for it does not
        // question the motor.
        [TestMethod]
        public void GetKnownState_IsUnknownBeforeAnyInformation()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);
            bus.State = ShutterState.At(new Position(33), ShutterMovement.Stopped);

            ShutterState state = service.GetKnownState(Id);

            Assert.IsFalse(state.HasKnownPosition);
            Assert.IsTrue(state.Movement == ShutterMovement.Unknown);
        }

        // Someone uses the wall remote: the known state follows the move and its end, although the box asked
        // for nothing.
        [TestMethod]
        public void GetKnownState_FollowsTheWallRemote()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateSimulatedBus(clock, new ShutterId[] { Id });
            IShutterService service = CreateService(bus);

            bus.PressWallRemote(Id, WallRemoteButton.Up);
            Assert.IsTrue(service.GetKnownState(Id).Movement == ShutterMovement.Opening);

            clock.AdvanceSeconds(20);
            bus.Advance();
            Assert.AreEqual(100, service.GetKnownState(Id).Position.Percent);
            Assert.IsTrue(service.GetKnownState(Id).Movement == ShutterMovement.Stopped);
        }

        // A shutter moved while out of reach, so the known state is outdated. A new reading corrects it.
        [TestMethod]
        public void GetKnownState_IsRefreshedByAReadingOnceReachableAgain()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateSimulatedBus(clock, new ShutterId[] { Id });
            IShutterService service = CreateService(bus);

            service.ReadState(Id);
            bus.SetReachable(Id, false);
            bus.PressWallRemote(Id, WallRemoteButton.Up);
            clock.AdvanceSeconds(20);
            bus.SetReachable(Id, true);
            Assert.AreEqual(0, service.GetKnownState(Id).Position.Percent);

            service.ReadState(Id);
            Assert.AreEqual(100, service.GetKnownState(Id).Position.Percent);
        }

        // A state received from a foreign shutter changes nothing, and does not add it to the known ones.
        [TestMethod]
        public void StateOfAShutterThatIsNotConfigured_IsIgnored()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            bus.Signal(new ShutterId(99), ShutterState.At(Position.Open, ShutterMovement.Stopped));

            Assert.IsFalse(service.GetKnownState(Id).HasKnownPosition);
            Assert.ThrowsException(typeof(ShutterNotFoundException), () => service.GetKnownState(new ShutterId(99)));
        }

        private static SimulatedShutterBus CreateSimulatedBus(FakeClock clock, ShutterId[] ids)
        {
            return new SimulatedShutterBus(clock, new SimulationOptions(ids, Position.Closed, TimeSpan.FromSeconds(20)));
        }

        // Ten open shutters, one out of reach: the nine others close, and the result names the missing one.
        [TestMethod]
        public void CloseAll_ClosesTheNineOthersAndReportsTheUnreachableOne()
        {
            FakeClock clock = new FakeClock();
            Shutter[] shutters = DemoShutters.Create();
            ShutterId[] ids = new ShutterId[shutters.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = shutters[i].Id;
            }

            SimulatedShutterBus bus = CreateSimulatedBus(clock, ids);
            IShutterService service = new ShutterService(new InMemoryShutterRepository(shutters), bus);
            service.OpenAll();
            clock.AdvanceSeconds(20);
            bus.SetReachable(ids[4], false);

            GroupCommandResultDto result = service.CloseAll();
            clock.AdvanceSeconds(20);

            Assert.AreEqual(10, result.RequestedCount);
            Assert.IsFalse(result.IsComplete);
            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual(shutters[4].Name, result.Failures[0].Shutter.Name);
            bus.SetReachable(ids[4], true);

            for (int i = 0; i < ids.Length; i++)
            {
                Assert.AreEqual(i == 4 ? 100 : 0, service.ReadState(ids[i]).Position.Percent);
            }
        }

        // The result keeps the cause of each failure, not only the name of the shutter: a broken motor and a
        // shutter out of reach do not call for the same advice.
        [TestMethod]
        public void GroupOrder_KeepsTheCauseOfEachFailure()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            Assert.IsTrue(service.RaiseAll(new MoveStep(10)).Failures[0].Code == ErrorCode.PositionUnknown);

            bus.IsFailing = true;
            bus.FailureCode = ErrorCode.ShutterFault;
            Assert.IsTrue(service.CloseAll().Failures[0].Code == ErrorCode.ShutterFault);
        }

        // The shutter starts moving while it is being read. What was signalled is newer than the answer, so the
        // answer must not replace it. The next reading is kept normally.
        [TestMethod]
        public void StateSignalledDuringAReading_IsNotReplacedByTheAnswer()
        {
            RecordingShutterBus bus = new RecordingShutterBus
            {
                State = ShutterState.At(Position.Open, ShutterMovement.Stopped),
                StateSignalledWhileReading = ShutterState.At(Position.Closed, ShutterMovement.Closing),
            };
            IShutterService service = CreateService(bus);

            service.ReadState(Id);
            Assert.AreEqual(0, service.GetKnownState(Id).Position.Percent);

            service.ReadState(Id);
            Assert.AreEqual(100, service.GetKnownState(Id).Position.Percent);
        }

        // Open all, stop all and go to all send the matching order, and report success when every shutter
        // answers.
        [TestMethod]
        public void OtherGroupOrders_AreSentAndComplete()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            Assert.IsTrue(service.OpenAll().IsComplete);
            Assert.AreEqual("Open 1", bus.LastOrder);
            Assert.IsTrue(service.StopAll().IsComplete);
            Assert.AreEqual("Stop 1", bus.LastOrder);
            Assert.IsTrue(service.GoToAll(new Position(50)).IsComplete);
            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        private static IShutterService CreateService(IShutterBus bus, Position? favoritePosition = null)
        {
            Calibration calibration = new Calibration(new CalibrationPoint[]
            {
                new CalibrationPoint(new Position(50), new Position(33)),
            });
            Shutter shutter = new Shutter(Id, "Salon", "", favoritePosition, calibration);

            return new ShutterService(new InMemoryShutterRepository(new Shutter[] { shutter }), bus);
        }
    }
}
