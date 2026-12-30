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

        [TestMethod]
        public void Run_ReportsTheUnreachableShutterAndMovesTheOthers()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);
            bus.SetReachable(LivingRoom, false);

            GroupCommandResultDto result = Run(bus, new ScenarioAction(ScenarioActionType.Open));
            clock.AdvanceSeconds(20);
            bus.SetReachable(LivingRoom, true);

            Assert.AreEqual(1, result.UnreachableShutters.Length);
            Assert.AreEqual("Living room", result.UnreachableShutters[0].Name);
            AssertPositions(bus, 100, 50, 100);
        }

        [TestMethod]
        public void Run_UnknownScenario_IsRefused()
        {
            IScenarioService service = CreateService(
                CreateBus(new FakeClock()),
                new ScenarioAction[] { new ScenarioAction(ScenarioActionType.Close) });

            Assert.ThrowsException(typeof(ScenarioNotFoundException), () => service.Run("Unknown"));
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
