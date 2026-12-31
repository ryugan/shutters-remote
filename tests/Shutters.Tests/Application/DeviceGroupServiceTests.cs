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
    public class DeviceGroupServiceTests
    {
        private static readonly DeviceId Bedroom = new(1);
        private static readonly DeviceId Office = new(2);
        private static readonly DeviceId Kitchen = new(3);

        /// <summary>
        /// Close, go to, open and stop reach the two shutters of the group. The kitchen, outside the group, never
        /// moves. A full travel takes 20 s, so 7 s of opening adds 35 %.
        /// </summary>
        [TestMethod]
        public void Orders_MoveOnlyTheDevicesOfTheGroup()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);
            IDeviceGroupService service = CreateService(bus);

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

        /// <summary>
        /// Each shutter of the group moves from its own position: from 0 and 100, raising by 30 gives 30 and 100.
        /// Lowering by 50 then gives 0 and 50. The kitchen, outside the group, never moves.
        /// </summary>
        [TestMethod]
        public void RaiseAndLower_MoveEachDeviceFromItsOwnPosition()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);
            IDeviceGroupService service = CreateService(bus);
            bus.Close(Bedroom);
            clock.AdvanceSeconds(20);

            Assert.IsTrue(service.Raise("Upstairs", new MoveStep(30)).IsComplete);
            clock.AdvanceSeconds(20);
            AssertPositions(bus, 30, 100, 100);

            Assert.IsTrue(service.Lower("Upstairs", new MoveStep(50)).IsComplete);
            clock.AdvanceSeconds(20);
            AssertPositions(bus, 0, 50, 100);
        }

        /// <summary>
        /// A shutter out of reach does not stop the group: the other one closes, and the result names the missing one.
        /// </summary>
        [TestMethod]
        public void UnreachableDevice_IsReportedAndTheOthersMove()
        {
            FakeClock clock = new();
            SimulatedDeviceBus bus = CreateBus(clock);
            bus.SetReachable(Bedroom, false);

            GroupCommandResultDto result = CreateService(bus).Close("Upstairs");
            clock.AdvanceSeconds(20);
            bus.SetReachable(Bedroom, true);

            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual("Bedroom", result.Failures[0].Device.Name);
            AssertPositions(bus, 100, 0, 100);
        }

        /// <summary>An order to a group that is not configured is an error, not a silent success.</summary>
        [TestMethod]
        public void UnknownGroup_IsRefused()
        {
            IDeviceGroupService service = CreateService(CreateBus(new FakeClock()));

            Assert.ThrowsException(typeof(DeviceGroupNotFoundException), () => service.Close("Garage"));
            Assert.ThrowsException(typeof(DeviceGroupNotFoundException), () => service.Close(""));
            Assert.ThrowsException(typeof(DeviceGroupNotFoundException), () => service.Close(null!));
        }

        private static IDeviceGroupService CreateService(IDeviceBus bus)
        {
            Shutter bedroom = new(Bedroom, "Bedroom");
            Shutter office = new(Office, "Office");
            IDeviceRepository devices = new InMemoryDeviceRepository(
                [bedroom, office, new Shutter(Kitchen, "Kitchen")]);
            DeviceGroup group = new("Upstairs", [bedroom, office]);

            return new DeviceGroupService(new StubDeviceGroupRepository(group), new DeviceService(devices, bus, new FakeClock()));
        }

        private static SimulatedDeviceBus CreateBus(FakeClock clock)
        {
            DeviceId[] ids = [Bedroom, Office, Kitchen];
            return new SimulatedDeviceBus(
                clock,
                new SimulationOptions(ids, Position.Open, SimulationOptions.DefaultFullTravelTime));
        }

        private static void AssertPositions(SimulatedDeviceBus bus, int bedroom, int office, int kitchen)
        {
            Assert.AreEqual(bedroom, bus.ReadState(Bedroom).Position.Percent);
            Assert.AreEqual(office, bus.ReadState(Office).Position.Percent);
            Assert.AreEqual(kitchen, bus.ReadState(Kitchen).Position.Percent);
        }
    }
}
