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
        private static readonly ShutterId Bedroom = new(1);
        private static readonly ShutterId LivingRoom = new(2);
        private static readonly ShutterId Kitchen = new(3);

        /// <summary>An action without a target, written "*" in the file, closes every shutter of the house.</summary>
        [TestMethod]
        public void Run_WithoutTarget_ActsOnEveryShutter()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock);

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
        public void Run_LastActionOfAShutterWins()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock);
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

        /// <summary>
        /// An action that targets the kitchen moves the kitchen only, and counts one shutter in the result.
        /// </summary>
        [TestMethod]
        public void Run_ForOneShutter_LeavesTheOthersAlone()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock);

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
        public void Run_FavoriteOfEveryShutter_SkipsThoseWithoutOne()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.GoToFavorite));
            clock.AdvanceSeconds(20);

            Assert.AreEqual(1, result.RequestedCount);
            AssertPositions(bus, 50, 40, 50);
        }

        /// <summary>
        /// A shutter out of reach does not stop the scenario: the others open, and the result names the missing one.
        /// </summary>
        [TestMethod]
        public void Run_ReportsTheUnreachableShutterAndMovesTheOthers()
        {
            FakeClock clock = new();
            SimulatedShutterBus bus = CreateBus(clock);
            bus.SetReachable(LivingRoom, false);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Open));
            clock.AdvanceSeconds(20);
            bus.SetReachable(LivingRoom, true);

            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual("Living room", result.Failures[0].Shutter.Name);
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

        private static Shutter[] Only(ShutterId id)
        {
            return [new(id, "Target")];
        }

        private static GroupCommandResultDto Run(IShutterBus bus, params ScenarioAction[] actions)
        {
            return CreateService(bus, actions).Run("Test");
        }

        private static IScenarioService CreateService(IShutterBus bus, ScenarioAction[] actions)
        {
            IShutterRepository shutters = new InMemoryShutterRepository(
            [
                new(Bedroom, "Bedroom"),
                new(LivingRoom, "Living room", "", new Position(40)),
                new(Kitchen, "Kitchen"),
            ]);

            return new ScenarioService(
                new StubScenarioRepository(new Scenario("Test", actions)),
                shutters,
                new ShutterService(shutters, bus, new FakeClock()));
        }

        private static SimulatedShutterBus CreateBus(FakeClock clock)
        {
            ShutterId[] ids = [Bedroom, LivingRoom, Kitchen];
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
