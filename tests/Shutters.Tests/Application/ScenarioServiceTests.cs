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
        private static readonly ShutterId Bedroom = new ShutterId(1);
        private static readonly ShutterId LivingRoom = new ShutterId(2);
        private static readonly ShutterId Kitchen = new ShutterId(3);

        // An action without a target, written "*" in the file, closes every shutter of the house.
        [TestMethod]
        public void Run_WithoutTarget_ActsOnEveryShutter()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Close));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(3, result.RequestedCount);
            Assert.IsTrue(result.IsComplete);
            AssertPositions(bus, 0, 0, 0);
        }

        // "Close everything, then living room at 30 %" sends one order per shutter, not two to the living
        // room: it goes straight to 30 %.
        [TestMethod]
        public void Run_LastActionOfAShutterWins()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);
            StateChangeRecorder recorder = new StateChangeRecorder(bus);

            GroupCommandResultDto result = Run(
                bus,
                new ScenarioAction(ScenarioActionType.Close),
                new ScenarioAction(ScenarioActionType.GoTo, Only(LivingRoom), new Position(30)));
            Assert.AreEqual(3, recorder.Count);
            clock.AdvanceSeconds(20);

            Assert.AreEqual(3, result.RequestedCount);
            AssertPositions(bus, 0, 30, 0);
        }

        // From 50 %, the bedroom raised by 30 reaches 80, and the kitchen lowered by 60 stops at 0.
        [TestMethod]
        public void Run_RaiseAndLower_MoveFromTheCurrentPosition()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(
                bus,
                new ScenarioAction(ScenarioActionType.Raise, Only(Bedroom), null, new MoveStep(30)),
                new ScenarioAction(ScenarioActionType.Lower, Only(Kitchen), null, new MoveStep(60)));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(2, result.RequestedCount);
            Assert.IsTrue(result.IsComplete);
            AssertPositions(bus, 80, 50, 0);
        }

        // An action that targets the kitchen moves the kitchen only, and counts one shutter in the result.
        [TestMethod]
        public void Run_ForOneShutter_LeavesTheOthersAlone()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Close, Only(Kitchen)));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(1, result.RequestedCount);
            AssertPositions(bus, 50, 50, 0);
        }

        // "Everyone to their favorite position" ignores the shutters without a favorite. They are not
        // failures, so the result does not count them.
        [TestMethod]
        public void Run_FavoriteOfEveryShutter_SkipsThoseWithoutOne()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.GoToFavorite));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(1, result.RequestedCount);
            AssertPositions(bus, 50, 40, 50);
        }

        // A shutter out of reach does not stop the scenario: the others open, and the result names the missing
        // one.
        [TestMethod]
        public void Run_ReportsTheUnreachableShutterAndMovesTheOthers()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);
            bus.SetReachable(LivingRoom, false);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Open));
            clock.AdvanceSeconds(20);
            bus.SetReachable(LivingRoom, true);

            Assert.AreEqual(1, result.FailedShutters.Length);
            Assert.AreEqual("Living room", result.FailedShutters[0].Name);
            AssertPositions(bus, 100, 50, 100);
        }

        // Running a scenario that is not configured is an error, not a silent success.
        [TestMethod]
        public void Run_UnknownScenario_IsRefused()
        {
            IScenarioService service = CreateService(
                CreateBus(new FakeClock()),
                new ScenarioAction[] { new ScenarioAction(ScenarioActionType.Close) });

            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run("Unknown"));
            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run(""));
            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run(null!));
        }

        private static Shutter[] Only(ShutterId id)
        {
            return new Shutter[] { new Shutter(id, "Target") };
        }

        private static GroupCommandResultDto Run(IShutterBus bus, params ScenarioAction[] actions)
        {
            return CreateService(bus, actions).Run("Test");
        }

        private static IScenarioService CreateService(IShutterBus bus, ScenarioAction[] actions)
        {
            IShutterRepository shutters = new InMemoryShutterRepository(new Shutter[]
            {
                new Shutter(Bedroom, "Bedroom"),
                new Shutter(LivingRoom, "Living room", "", new Position(40)),
                new Shutter(Kitchen, "Kitchen"),
            });

            return new ScenarioService(
                new StubScenarioRepository(new Scenario("Test", actions)),
                shutters,
                new ShutterService(shutters, bus));
        }

        private static SimulatedShutterBus CreateBus(FakeClock clock)
        {
            ShutterId[] ids = new ShutterId[] { Bedroom, LivingRoom, Kitchen };
            return new SimulatedShutterBus(clock, new SimulationOptions(ids, new Position(50), TimeSpan.FromSeconds(20)));
        }

        private static void AssertPositions(SimulatedShutterBus bus, int bedroom, int livingRoom, int kitchen)
        {
            Assert.AreEqual(bedroom, bus.ReadState(Bedroom).Position.Percent);
            Assert.AreEqual(livingRoom, bus.ReadState(LivingRoom).Position.Percent);
            Assert.AreEqual(kitchen, bus.ReadState(Kitchen).Position.Percent);
        }
    }
}
