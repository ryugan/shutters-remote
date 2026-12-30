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

        [TestMethod]
        public void ReadState_KeepsAnUnknownPositionUnknown()
        {
            IShutterService service = CreateService(new RecordingShutterBus());

            Assert.IsFalse(service.ReadState(Id).HasKnownPosition);
        }

        [TestMethod]
        public void GoTo_SendsTheCalibratedPosition()
        {
            RecordingShutterBus bus = new RecordingShutterBus();

            CreateService(bus).GoTo(Id, new Position(50));

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        [TestMethod]
        public void GoToFavorite_SendsTheCalibratedFavoritePosition()
        {
            RecordingShutterBus bus = new RecordingShutterBus();

            CreateService(bus, new Position(50)).GoToFavorite(Id);

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

        [TestMethod]
        public void GoToFavorite_WithoutFavoritePosition_IsRefused()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);

            Assert.ThrowsException(typeof(InvalidOperationException), () => service.GoToFavorite(Id));
            Assert.AreEqual(0, bus.OrderCount);
        }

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

        [TestMethod]
        public void GoTo_TheCurrentPositionWhileMoving_IsSent()
        {
            RecordingShutterBus bus = new RecordingShutterBus();
            IShutterService service = CreateService(bus);
            bus.State = ShutterState.At(new Position(33), ShutterMovement.Closing);

            service.GoTo(Id, new Position(50));

            Assert.AreEqual("GoTo 33 1", bus.LastOrder);
        }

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
            Assert.AreEqual(1, result.UnreachableShutters.Length);
            Assert.AreEqual(shutters[4].Name, result.UnreachableShutters[0].Name);
            bus.SetReachable(ids[4], true);

            for (int i = 0; i < ids.Length; i++)
            {
                Assert.AreEqual(i == 4 ? 100 : 0, service.ReadState(ids[i]).Position.Percent);
            }
        }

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
