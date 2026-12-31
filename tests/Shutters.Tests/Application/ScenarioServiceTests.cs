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
    public class ScenarioServiceTests
    {
        private static readonly DeviceId Bedroom = new(1);
        private static readonly DeviceId LivingRoom = new(2);
        private static readonly DeviceId Kitchen = new(3);

        /// <summary>An action without a target, written "*" in the file, closes every shutter of the house.</summary>
        [TestMethod]
        public void Run_WithoutTarget_ActsOnEveryDevice()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Close));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(3, result.RequestedCount);
            Assert.IsTrue(result.IsComplete);
            AssertPositions(bus, 0, 0, 0);
        }

        /// <summary>
        /// "Close everything, then living room at 30 %" sends one order per shutter, not two to the living room: it
        /// goes straight to 30 %.
        /// </summary>
        [TestMethod]
        public void Run_LastActionOfADeviceWins()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);
            StateChangeRecorder recorder = new(bus);

            GroupCommandResultDto result = Run(
                bus,
                new ScenarioAction(ScenarioActionType.Close),
                new ScenarioAction(ScenarioActionType.GoTo, Only(LivingRoom), new Position(30)));
            Assert.AreEqual(3, recorder.Count);
            clock.AdvanceSeconds(20);

            Assert.AreEqual(3, result.RequestedCount);
            AssertPositions(bus, 0, 30, 0);
        }

        /// <summary>From 50 %, the bedroom raised by 30 reaches 80, and the kitchen lowered by 60 stops at 0.</summary>
        [TestMethod]
        public void Run_RaiseAndLower_MoveFromTheCurrentPosition()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(
                bus,
                new ScenarioAction(ScenarioActionType.Raise, Only(Bedroom), null, new MoveStep(30)),
                new ScenarioAction(ScenarioActionType.Lower, Only(Kitchen), null, new MoveStep(60)));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(2, result.RequestedCount);
            Assert.IsTrue(result.IsComplete);
            AssertPositions(bus, 80, 50, 0);
        }

        /// <summary>
        /// An action that targets the kitchen moves the kitchen only, and counts one shutter in the result.
        /// </summary>
        [TestMethod]
        public void Run_ForOneDevice_LeavesTheOthersAlone()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Close, Only(Kitchen)));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(1, result.RequestedCount);
            AssertPositions(bus, 50, 50, 0);
        }

        /// <summary>
        /// "Everyone to their favorite position" ignores the shutters without a favorite. They are not failures, so the
        /// result does not count them.
        /// </summary>
        [TestMethod]
        public void Run_FavoriteOfEveryDevice_SkipsThoseWithoutOne()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.GoToFavorite));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(1, result.RequestedCount);
            AssertPositions(bus, 50, 40, 50);
        }

        /// <summary>
        /// A shutter out of reach does not stop the scenario: the others open, and the result names the missing one.
        /// </summary>
        [TestMethod]
        public void Run_ReportsTheUnreachableDeviceAndMovesTheOthers()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);
            bus.SetReachable(LivingRoom, false);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Open));
            clock.AdvanceSeconds(20);
            bus.SetReachable(LivingRoom, true);

            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual("Living room", result.Failures[0].Device.Name);
            AssertPositions(bus, 100, 50, 100);
        }

        /// <summary>Running a scenario that is not configured is an error, not a silent success.</summary>
        [TestMethod]
        public void Run_UnknownScenario_IsRefused()
        {
            IScenarioService service = CreateService(
                CreateBus(new FakeClock()),
                [new(ScenarioActionType.Close)]);

            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run("Unknown"));
            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run(""));
            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run(null!));
        }

        private static Device[] Only(DeviceId id)
        {
            return [new Shutter(id, "Target")];
        }

        private static GroupCommandResultDto Run(IDeviceBus bus, params ScenarioAction[] actions)
        {
            return CreateService(bus, actions).Run("Test");
        }

        private static IScenarioService CreateService(IDeviceBus bus, ScenarioAction[] actions)
        {
            IDeviceRepository devices = new InMemoryDeviceRepository(
            [
                new Shutter(Bedroom, "Bedroom"),
                new Shutter(LivingRoom, "Living room", "", new Position(40)),
                new Shutter(Kitchen, "Kitchen"),
            ]);

            return new ScenarioService(
                new StubScenarioRepository(new Scenario("Test", actions)),
                devices,
                new DeviceService(devices, bus, new FakeClock()));
        }

        private static SimulatedDeviceBus CreateBus(FakeClock clock)
        {
            DeviceId[] ids = [Bedroom, LivingRoom, Kitchen];
            return new SimulatedDeviceBus(clock, new SimulationOptions(ids, new Position(50), TimeSpan.FromSeconds(20)));
        }

        private static void AssertPositions(SimulatedDeviceBus bus, int bedroom, int livingRoom, int kitchen)
        {
            Assert.AreEqual(bedroom, bus.ReadState(Bedroom).Position.Percent);
            Assert.AreEqual(livingRoom, bus.ReadState(LivingRoom).Position.Percent);
            Assert.AreEqual(kitchen, bus.ReadState(Kitchen).Position.Percent);
        }
    }
}
