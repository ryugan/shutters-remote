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
    public class ShutterGroupServiceTests
    {
        private static readonly ShutterId Bedroom = new ShutterId(1);
        private static readonly ShutterId Office = new ShutterId(2);
        private static readonly ShutterId Kitchen = new ShutterId(3);

        // Close, go to, open and stop reach the two shutters of the group. The kitchen, outside the group,
        // never moves. A full travel takes 20 s, so 7 s of opening adds 35 %.
        [TestMethod]
        public void Orders_MoveOnlyTheShuttersOfTheGroup()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);
            IShutterGroupService service = CreateService(bus);

            GroupCommandResultDto result = service.Close("Upstairs");
            clock.AdvanceSeconds(20);
            Assert.AreEqual(2, result.RequestedCount);
            AssertPositions(bus, 0, 0, 100);

            service.GoTo("Upstairs", new Position(30));
            clock.AdvanceSeconds(20);
            AssertPositions(bus, 30, 30, 100);

            service.Open("Upstairs");
            clock.AdvanceSeconds(7);
            service.Stop("Upstairs");
            clock.AdvanceSeconds(20);
            AssertPositions(bus, 65, 65, 100);
        }

        // Each shutter of the group moves from its own position: from 0 and 100, raising by 30 gives 30 and 100.
        // Lowering by 50 then gives 0 and 50. The kitchen, outside the group, never moves.
        [TestMethod]
        public void RaiseAndLower_MoveEachShutterFromItsOwnPosition()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);
            IShutterGroupService service = CreateService(bus);
            bus.Close(Bedroom);
            clock.AdvanceSeconds(20);

            Assert.IsTrue(service.Raise("Upstairs", new MoveStep(30)).IsComplete);
            clock.AdvanceSeconds(20);
            AssertPositions(bus, 30, 100, 100);

            Assert.IsTrue(service.Lower("Upstairs", new MoveStep(50)).IsComplete);
            clock.AdvanceSeconds(20);
            AssertPositions(bus, 0, 50, 100);
        }

        // A shutter out of reach does not stop the group: the other one closes, and the result names the
        // missing one.
        [TestMethod]
        public void UnreachableShutter_IsReportedAndTheOthersMove()
        {
            FakeClock clock = new FakeClock();
            SimulatedShutterBus bus = CreateBus(clock);
            bus.SetReachable(Bedroom, false);

            GroupCommandResultDto result = CreateService(bus).Close("Upstairs");
            clock.AdvanceSeconds(20);
            bus.SetReachable(Bedroom, true);

            Assert.AreEqual(1, result.FailedShutters.Length);
            Assert.AreEqual("Bedroom", result.FailedShutters[0].Name);
            AssertPositions(bus, 100, 0, 100);
        }

        // An order to a group that is not configured is an error, not a silent success.
        [TestMethod]
        public void UnknownGroup_IsRefused()
        {
            IShutterGroupService service = CreateService(CreateBus(new FakeClock()));

            Assert.ThrowsException(typeof(ShutterGroupNotFoundException), () => service.Close("Garage"));
            Assert.ThrowsException(typeof(ShutterGroupNotFoundException), () => service.Close(""));
            Assert.ThrowsException(typeof(ShutterGroupNotFoundException), () => service.Close(null!));
        }

        private static IShutterGroupService CreateService(IShutterBus bus)
        {
            Shutter bedroom = new Shutter(Bedroom, "Bedroom");
            Shutter office = new Shutter(Office, "Office");
            IShutterRepository shutters = new InMemoryShutterRepository(
                new Shutter[] { bedroom, office, new Shutter(Kitchen, "Kitchen") });
            ShutterGroup group = new ShutterGroup("Upstairs", new Shutter[] { bedroom, office });

            return new ShutterGroupService(new StubShutterGroupRepository(group), new ShutterService(shutters, bus));
        }

        private static SimulatedShutterBus CreateBus(FakeClock clock)
        {
            ShutterId[] ids = new ShutterId[] { Bedroom, Office, Kitchen };
            return new SimulatedShutterBus(
                clock,
                new SimulationOptions(ids, Position.Open, SimulationOptions.DefaultFullTravelTime));
        }

        private static void AssertPositions(SimulatedShutterBus bus, int bedroom, int office, int kitchen)
        {
            Assert.AreEqual(bedroom, bus.ReadState(Bedroom).Position.Percent);
            Assert.AreEqual(office, bus.ReadState(Office).Position.Percent);
            Assert.AreEqual(kitchen, bus.ReadState(Kitchen).Position.Percent);
        }
    }
}
