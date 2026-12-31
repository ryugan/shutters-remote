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
    public class DeviceServiceTests
    {
        private static readonly DeviceId Id = new(1);

        /// <summary>Open, close and stop each send the matching order, to the right shutter.</summary>
        [TestMethod]
        public void Orders_AreSentToTheRequestedDevice()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            service.Open(Id);
            Assert.AreEqual("Open 1", bus.LastOrder);
            service.Close(Id);
            Assert.AreEqual("Close 1", bus.LastOrder);
            service.Stop(Id);
            Assert.AreEqual("Stop 1", bus.LastOrder);
        }

        /// <summary>An order to a shutter that is not configured is refused before anything is sent.</summary>
        [TestMethod]
        public void UnknownDevice_IsRefusedWithoutAnyOrder()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);
            DeviceId unknownId = new(99);

            Assert.ThrowsException(typeof(DeviceNotFoundException), () => service.Open(unknownId));
            Assert.ThrowsException(typeof(DeviceNotFoundException), () => service.Close(unknownId));
            Assert.ThrowsException(typeof(DeviceNotFoundException), () => service.Stop(unknownId));
            Assert.AreEqual(0, bus.OrderCount);
        }

        /// <summary>
        /// The motor says 33, and this shutter is calibrated so that 33 means really half open. The caller must see 50.
        /// </summary>
        [TestMethod]
        public void ReadState_ReturnsTheRealOpening()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);
            bus.State = DeviceState.At(new Position(33), DeviceMovement.Closing);

            DeviceState state = service.ReadState(Id);

            Assert.AreEqual(50, state.Position.Percent);
            Assert.IsTrue(state.Movement == DeviceMovement.Closing);
        }

        /// <summary>When the motor does not know its position, the service says so instead of inventing one.</summary>
        [TestMethod]
        public void ReadState_KeepsAnUnknownPositionUnknown()
        {
            IDeviceService service = CreateService(new RecordingDeviceBus());

            Assert.IsFalse(service.ReadState(Id).HasKnownPosition);
        }

        /// <summary>Asking for a real opening of 50 % sends 33 to the motor, following the calibration.</summary>
        [TestMethod]
        public void GoTo_SendsTheCalibratedPosition()
        {
            RecordingDeviceBus bus = new();

            CreateService(bus).GoTo(Id, new Position(50));

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        /// <summary>
        /// The favorite is a real opening too, so it goes through the calibration like any other position.
        /// </summary>
        [TestMethod]
        public void GoToFavorite_SendsTheCalibratedFavoritePosition()
        {
            RecordingDeviceBus bus = new();

            CreateService(bus, new Position(50)).GoToFavorite(Id);

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        /// <summary>Without a favorite position, the order is refused and the shutter does not move.</summary>
        [TestMethod]
        public void GoToFavorite_WithoutFavoritePosition_IsRefused()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            Assert.ThrowsException(typeof(NoFavoritePositionException), () => service.GoToFavorite(Id));
            Assert.AreEqual(0, bus.OrderCount);
        }

        /// <summary>
        /// Asking a stopped shutter for the position it already shows must not move it. Checked for every motor
        /// position, because the calibration rounds.
        /// </summary>
        [TestMethod]
        public void GoTo_ThePositionJustRead_SendsNothing()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            for (int percent = Position.MinPercent; percent <= Position.MaxPercent; percent++)
            {
                bus.State = DeviceState.At(new Position(percent), DeviceMovement.Stopped);
                service.GoTo(Id, service.ReadState(Id).Position);
            }

            Assert.AreEqual(0, bus.OrderCount);
        }

        /// <summary>
        /// A moving shutter that passes the requested position still needs the order, otherwise it would go on.
        /// </summary>
        [TestMethod]
        public void GoTo_TheCurrentPositionWhileMoving_IsSent()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);
            bus.State = DeviceState.At(new Position(33), DeviceMovement.Closing);

            service.GoTo(Id, new Position(50));

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        /// <summary>
        /// The motor says 33, which is really 50 % on this shutter. Raising by 25 aims at a real 75 %, which is 67 for
        /// the motor. Lowering by 25 aims at 25 %, which is 17.
        /// </summary>
        [TestMethod]
        public void RaiseAndLower_StartFromTheRealOpening()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);
            bus.State = DeviceState.At(new Position(33), DeviceMovement.Stopped);

            service.Raise(Id, new MoveStep(25));
            Assert.AreEqual("GoTo 67 1", bus.LastOrder);
            service.Lower(Id, new MoveStep(25));
            Assert.AreEqual("GoTo 17 1", bus.LastOrder);
        }

        /// <summary>Raising an open shutter or lowering a closed one has nothing to do, so no order leaves.</summary>
        [TestMethod]
        public void RaiseAndLower_AtTheEnd_SendNothing()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            bus.State = DeviceState.At(Position.Open, DeviceMovement.Stopped);
            service.Raise(Id, new MoveStep(10));
            bus.State = DeviceState.At(Position.Closed, DeviceMovement.Stopped);
            service.Lower(Id, new MoveStep(10));

            Assert.AreEqual(0, bus.OrderCount);
        }

        /// <summary>
        /// "10 % more" means nothing without a starting point: the order is refused instead of guessed.
        /// </summary>
        [TestMethod]
        public void RaiseAndLower_FromAnUnknownPosition_AreRefused()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            Assert.ThrowsException(typeof(DevicePositionUnknownException), () => service.Raise(Id, new MoveStep(10)));
            Assert.ThrowsException(typeof(DevicePositionUnknownException), () => service.Lower(Id, new MoveStep(10)));
            Assert.AreEqual(0, bus.OrderCount);
        }

        /// <summary>
        /// For all the shutters at once, an unknown position does not raise an error: the shutter is named in the
        /// result, like one that does not answer.
        /// </summary>
        [TestMethod]
        public void RaiseAllAndLowerAll_ReportADeviceWithAnUnknownPosition()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            Assert.AreEqual("Salon", service.RaiseAll(new MoveStep(10)).Failures[0].Device.Name);
            Assert.AreEqual("Salon", service.LowerAll(new MoveStep(10)).Failures[0].Device.Name);
            Assert.AreEqual(0, bus.OrderCount);

            bus.State = DeviceState.At(new Position(33), DeviceMovement.Stopped);
            Assert.IsTrue(service.RaiseAll(new MoveStep(25)).IsComplete);
            Assert.AreEqual("GoTo 67 1", bus.LastOrder);
            Assert.IsTrue(service.LowerAll(new MoveStep(25)).IsComplete);
            Assert.AreEqual("GoTo 17 1", bus.LastOrder);
        }

        /// <summary>
        /// At startup nothing is known yet: the last known state is "unknown", and asking for it does not question the
        /// motor.
        /// </summary>
        [TestMethod]
        public void GetKnownState_IsUnknownBeforeAnyInformation()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);
            bus.State = DeviceState.At(new Position(33), DeviceMovement.Stopped);

            DeviceState state = service.GetKnownState(Id);

            Assert.IsFalse(state.HasKnownPosition);
            Assert.IsTrue(state.Movement == DeviceMovement.Unknown);
        }

        /// <summary>
        /// Someone uses the wall remote: the known state follows the move and its end, although the box asked for
        /// nothing.
        /// </summary>
        [TestMethod]
        public void GetKnownState_FollowsTheWallRemote()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateSimulatedBus(clock, [Id]);
            IDeviceService service = CreateService(bus);

            bus.PressWallRemote(Id, WallRemoteButton.Up);
            Assert.IsTrue(service.GetKnownState(Id).Movement == DeviceMovement.Opening);

            clock.AdvanceSeconds(20);
            bus.Advance();
            Assert.AreEqual(100, service.GetKnownState(Id).Position.Percent);
            Assert.IsTrue(service.GetKnownState(Id).Movement == DeviceMovement.Stopped);
        }

        /// <summary>
        /// A shutter moved while out of reach, so the known state is outdated. A new reading corrects it.
        /// </summary>
        [TestMethod]
        public void GetKnownState_IsRefreshedByAReadingOnceReachableAgain()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateSimulatedBus(clock, [Id]);
            IDeviceService service = CreateService(bus);

            service.ReadState(Id);
            bus.SetReachable(Id, false);
            bus.PressWallRemote(Id, WallRemoteButton.Up);
            clock.AdvanceSeconds(20);
            bus.SetReachable(Id, true);
            Assert.AreEqual(0, service.GetKnownState(Id).Position.Percent);

            service.ReadState(Id);
            Assert.AreEqual(100, service.GetKnownState(Id).Position.Percent);
        }

        /// <summary>
        /// A state received from a foreign shutter changes nothing, and does not add it to the known ones.
        /// </summary>
        [TestMethod]
        public void StateOfADeviceThatIsNotConfigured_IsIgnored()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            bus.Signal(new DeviceId(99), DeviceState.At(Position.Open, DeviceMovement.Stopped));

            Assert.IsFalse(service.GetKnownState(Id).HasKnownPosition);
            Assert.ThrowsException(typeof(DeviceNotFoundException), () => service.GetKnownState(new DeviceId(99)));
        }

        private static SimulatedDeviceBus CreateSimulatedBus(FakeClock clock, DeviceId[] ids)
        {
            return new SimulatedDeviceBus(clock, new SimulationOptions(ids, Position.Closed, TimeSpan.FromSeconds(20)));
        }

        /// <summary>
        /// Ten open shutters, one out of reach: the nine others close, and the result names the missing one.
        /// </summary>
        [TestMethod]
        public void CloseAll_ClosesTheNineOthersAndReportsTheUnreachableOne()
        {
            FakeClock clock = new();
            Device[] devices = DemoShutters.Create();
            DeviceId[] ids = new DeviceId[devices.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = devices[i].Id;
            }

            SimulatedDeviceBus bus = CreateSimulatedBus(clock, ids);
            IDeviceService service = new DeviceService(new InMemoryDeviceRepository(devices), bus, new FakeClock());
            service.OpenAll();
            clock.AdvanceSeconds(20);
            bus.SetReachable(ids[4], false);

            GroupCommandResultDto result = service.CloseAll();
            clock.AdvanceSeconds(20);

            Assert.AreEqual(10, result.RequestedCount);
            Assert.IsFalse(result.IsComplete);
            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual(devices[4].Name, result.Failures[0].Device.Name);
            bus.SetReachable(ids[4], true);

            for (int i = 0; i < ids.Length; i++)
            {
                Assert.AreEqual(i == 4 ? 100 : 0, service.ReadState(ids[i]).Position.Percent);
            }
        }

        /// <summary>
        /// The result keeps the cause of each failure, not only the name of the shutter: a broken motor and a shutter
        /// out of reach do not call for the same advice.
        /// </summary>
        [TestMethod]
        public void GroupOrder_KeepsTheCauseOfEachFailure()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            Assert.IsTrue(service.RaiseAll(new MoveStep(10)).Failures[0].Code == ErrorCode.PositionUnknown);

            bus.IsFailing = true;
            bus.FailureCode = ErrorCode.DeviceFault;
            Assert.IsTrue(service.CloseAll().Failures[0].Code == ErrorCode.DeviceFault);
        }

        /// <summary>
        /// The shutter starts moving while it is being read. What was signalled is newer than the answer, so the answer
        /// must not replace it. The next reading is kept normally.
        /// </summary>
        [TestMethod]
        public void StateSignalledDuringAReading_IsNotReplacedByTheAnswer()
        {
            RecordingDeviceBus bus = new()
            {
                State = DeviceState.At(Position.Open, DeviceMovement.Stopped),
                StateSignalledWhileReading = DeviceState.At(Position.Closed, DeviceMovement.Closing),
            };
            IDeviceService service = CreateService(bus);

            service.ReadState(Id);
            Assert.AreEqual(0, service.GetKnownState(Id).Position.Percent);

            service.ReadState(Id);
            Assert.AreEqual(100, service.GetKnownState(Id).Position.Percent);
        }

        /// <summary>
        /// Open all, stop all and go to all send the matching order, and report success when every shutter answers.
        /// </summary>
        [TestMethod]
        public void OtherGroupOrders_AreSentAndComplete()
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus);

            Assert.IsTrue(service.OpenAll().IsComplete);
            Assert.AreEqual("Open 1", bus.LastOrder);
            Assert.IsTrue(service.StopAll().IsComplete);
            Assert.AreEqual("Stop 1", bus.LastOrder);
            Assert.IsTrue(service.GoToAll(new Position(50)).IsComplete);
            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        private static IDeviceService CreateService(IDeviceBus bus, Position? favoritePosition = null)
        {
            Calibration calibration = new(
            [
                new(new Position(50), new Position(33)),
            ]);
            Shutter device = new(Id, "Salon", "", favoritePosition, calibration);

            return new DeviceService(new InMemoryDeviceRepository([device]), bus, new FakeClock());
        }
    }
}
