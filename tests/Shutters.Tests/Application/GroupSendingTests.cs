using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Application.Implementations;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    /// <summary>The two other ways to send an order to several devices, beside the usual one.</summary>
    [TestClass]
    public class GroupSendingTests
    {
        private static readonly DeviceId Bedroom = new(1);
        private static readonly DeviceId Office = new(2);
        private static readonly DeviceId Kitchen = new(3);
        private static readonly TimeSpan Silence = new(0, 1, 0);

        /// <summary>
        /// "Close everything" is one message instead of three, and so are "open" and "go to 30 %". No device is asked
        /// for its position first.
        /// </summary>
        [TestMethod]
        public void Group_ReceivesOneMessage()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen);
            IDeviceService service = CreateService(bus, new FakeClock());

            Assert.AreEqual(3, service.CloseAll().RequestedCount);
            service.OpenAll();
            Assert.IsTrue(service.GoToAll(new Position(30)).IsComplete);

            Assert.AreEqual("1, 0, 3 30, ", bus.GroupOrders);
            Assert.AreEqual(0, bus.OrderCount);
            Assert.AreEqual(0, bus.ReadCount);
        }

        /// <summary>
        /// Two devices out of three form no group: each one gets its own order, as usual. The same goes for a link
        /// that knows groups when the setting is off.
        /// </summary>
        [TestMethod]
        public void WithoutTheRightGroup_OrdersAreSentOneByOne()
        {
            RecordingGroupBus bus = new(Bedroom, Office);
            Assert.IsTrue(CreateService(bus, new FakeClock()).CloseAll().IsComplete);
            Assert.AreEqual(3, bus.OrderCount);

            RecordingGroupBus unused = new(Bedroom, Office, Kitchen);
            new DeviceService(CreateDevices(), unused, new FakeClock()).CloseAll();
            Assert.AreEqual(3, unused.OrderCount);
            Assert.AreEqual("", unused.GroupOrders);
        }

        /// <summary>Raising depends on the position of each device: it cannot be one message.</summary>
        [TestMethod]
        public void RelativeMove_IsNeverSentToTheGroup()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen) { State = DeviceState.At(new Position(50), DeviceMovement.Stopped) };

            Assert.IsTrue(CreateService(bus, new FakeClock()).RaiseAll(new MoveStep(20)).IsComplete);

            Assert.AreEqual(3, bus.OrderCount);
            Assert.AreEqual("", bus.GroupOrders);
        }

        /// <summary>
        /// The same opening needs two motor positions when one shutter is calibrated: one message would put it at the
        /// wrong place. Fully closed is the same for both, and stays one message.
        /// </summary>
        [TestMethod]
        public void DifferentCalibrations_AreNotMixedInOnePosition()
        {
            RecordingGroupBus bus = new(Bedroom, Office);
            Calibration calibration = new([new CalibrationPoint(new Position(50), new Position(70))]);
            InMemoryDeviceRepository devices = new(
            [
                new Shutter(Bedroom, "Bedroom"),
                new Shutter(Office, "Office", "", null, calibration),
            ]);
            IDeviceService service = new DeviceService(devices, bus, new FakeClock(), new GroupSendingOptions(1, true));

            service.GoToAll(new Position(50));
            Assert.AreEqual(2, bus.OrderCount);
            service.GoToAll(Position.Closed);

            Assert.AreEqual("3 0, ", bus.GroupOrders);
            Assert.AreEqual(2, bus.OrderCount);
        }

        /// <summary>
        /// The scenario closes two devices and sends the third to 30 %: one message for the pair, one order for the
        /// other.
        /// </summary>
        [TestMethod]
        public void Scenario_UsesTheGroupForWhatItCovers()
        {
            RecordingGroupBus bus = new(Bedroom, Office);
            InMemoryDeviceRepository devices = CreateDevices();
            Scenario scenario = new(
                "Test",
                [
                    new ScenarioAction(ScenarioActionType.Close),
                    new ScenarioAction(ScenarioActionType.GoTo, [devices.FindById(Kitchen)!], new Position(30)),
                ]);

            GroupCommandResultDto result = new ScenarioService(
                new StubScenarioRepository(scenario),
                devices,
                CreateService(bus, new FakeClock())).Run("Test");

            Assert.AreEqual(3, result.RequestedCount);
            Assert.AreEqual("1, ", bus.GroupOrders);
            Assert.AreEqual("GoTo 30 3", bus.LastOrder);
            Assert.AreEqual(1, bus.OrderCount);
        }

        /// <summary>
        /// The scenario finds its group once, at startup, and runs as often as wanted. Whether the group is ready is
        /// asked each time: here the devices join it between two runs.
        /// </summary>
        [TestMethod]
        public void Scenario_FindsItsGroupOnceAndChecksItEachTime()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen) { IsReady = false };
            ScenarioService service = new(
                new StubScenarioRepository(new Scenario("Test", [new ScenarioAction(ScenarioActionType.Close)])),
                CreateDevices(),
                CreateService(bus, new FakeClock()));

            service.Run("Test");
            Assert.AreEqual(3, bus.OrderCount);
            Assert.AreEqual("", bus.GroupOrders);

            bus.IsReady = true;
            service.Run("Test");
            service.Run("Test");
            Assert.AreEqual(3, bus.OrderCount);
            Assert.AreEqual("1, 1, ", bus.GroupOrders);
            Assert.AreEqual(1, bus.FindCount);
        }

        /// <summary>Opening, closing and stopping a group of the file are found at startup, not at each order.</summary>
        [TestMethod]
        public void DeviceGroup_IsPreparedAtStartup()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen);
            Device[] members = CreateDevices().GetAll();
            DeviceGroupService service = new(new StubDeviceGroupRepository(new DeviceGroup("House", members)), CreateService(bus, new FakeClock()));
            int prepared = bus.FindCount;

            service.Close("House");
            service.Open("House");
            service.Stop("House");

            Assert.AreEqual("1, 0, 2, ", bus.GroupOrders);
            Assert.AreEqual(prepared, bus.FindCount);
        }

        /// <summary>
        /// The message did not leave: the three devices are in the failures, and nothing is sent again one by one,
        /// since some of them may have heard it.
        /// </summary>
        [TestMethod]
        public void GroupFailure_ConcernsEveryDeviceAndIsNotSentAgain()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen) { IsGroupFailing = true };

            GroupCommandResultDto result = CreateService(bus, new FakeClock()).CloseAll();

            Assert.AreEqual(3, result.Failures.Length);
            Assert.AreEqual("Kitchen", result.Failures[2].Device.Name);
            Assert.IsTrue(result.Failures[0].Code == ErrorCode.ModuleUnreachable);
            Assert.AreEqual(0, bus.OrderCount);
        }

        /// <summary>
        /// Nobody confirms a message for a group. The kitchen, which did not hear it, is found by its silence and
        /// asked, exactly like after an order of its own.
        /// </summary>
        [TestMethod]
        public void DeviceThatDidNotHear_IsAskedAfterItsSilence()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen);
            FakeClock clock = new();
            IDeviceService service = CreateService(bus, clock);
            service.CloseAll();
            bus.Signal(Bedroom, DeviceState.At(Position.Closed, DeviceMovement.Stopped));
            bus.Signal(Office, DeviceState.At(Position.Closed, DeviceMovement.Stopped));
            clock.AdvanceSeconds(60);

            Assert.AreEqual(1, service.ReadSilentDevices(Silence).RequestedCount);
            Assert.AreEqual(1, bus.ReadCount);
        }

        /// <summary>
        /// A stop that a shutter did not hear would leave it moving, and nothing would tell. So the message for all
        /// leaves first, for its speed, then each device is asked to stop and confirms it.
        /// </summary>
        [TestMethod]
        public void GroupStop_IsConfirmedByEachDevice()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen);

            GroupCommandResultDto result = CreateService(bus, new FakeClock()).StopAll();

            Assert.IsTrue(result.IsComplete);
            Assert.AreEqual("2, ", bus.GroupOrders);
            Assert.AreEqual(3, bus.OrderCount);
            Assert.AreEqual("Stop 3", bus.LastOrder);
        }

        /// <summary>The devices do not confirm the stop: the caller knows it, for each of them.</summary>
        [TestMethod]
        public void GroupStopWithoutAnswer_IsAFailure()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen) { IsFailing = true, FailureCode = ErrorCode.DeviceUnreachable };

            GroupCommandResultDto result = CreateService(bus, new FakeClock()).StopAll();

            Assert.AreEqual(3, result.Failures.Length);
            Assert.IsTrue(result.Failures[0].Code == ErrorCode.DeviceUnreachable);
        }

        /// <summary>The message for all does not leave: each device is still asked to stop.</summary>
        [TestMethod]
        public void GroupStopThatDoesNotLeave_StillStopsEachDevice()
        {
            RecordingGroupBus bus = new(Bedroom, Office, Kitchen) { IsGroupFailing = true };

            Assert.IsTrue(CreateService(bus, new FakeClock()).StopAll().IsComplete);
            Assert.AreEqual(3, bus.OrderCount);
        }

        /// <summary>
        /// With two orders at once, the third device starts as soon as one of the first two has its answer, and
        /// everyone is served.
        /// </summary>
        [TestMethod]
        public void SeveralAtOnce_NeverExceedTheLimit()
        {
            MeetingDeviceBus bus = new();
            using DeviceService service = new(CreateDevices(), bus, new FakeClock(), new GroupSendingOptions(2, false));

            GroupCommandResultDto result = service.CloseAll();

            Assert.IsTrue(result.IsComplete);
            Assert.AreEqual(3, bus.OrderCount);
            Assert.AreEqual(2, bus.MostAtOnce);
        }

        /// <summary>By default one order waits for the previous one, whatever the number of devices.</summary>
        [TestMethod]
        public void ByDefault_OneOrderAtATime()
        {
            MeetingDeviceBus bus = new();

            new DeviceService(CreateDevices(), bus, new FakeClock()).CloseAll();

            Assert.AreEqual(3, bus.OrderCount);
            Assert.AreEqual(1, bus.MostAtOnce);
        }

        /// <summary>The failures keep the order of the devices, even when the answers come in another order.</summary>
        [TestMethod]
        public void SeveralAtOnce_ReportTheFailuresInOrder()
        {
            RecordingDeviceBus bus = new() { IsFailing = true, FailureCode = ErrorCode.DeviceUnreachable };
            using DeviceService service = new(CreateDevices(), bus, new FakeClock(), new GroupSendingOptions(3, false));

            GroupCommandResultDto result = service.CloseAll();

            Assert.AreEqual(3, result.Failures.Length);
            Assert.AreEqual("Bedroom", result.Failures[0].Device.Name);
            Assert.AreEqual("Office", result.Failures[1].Device.Name);
            Assert.AreEqual("Kitchen", result.Failures[2].Device.Name);
        }

        /// <summary>A bug on another thread is not lost: the caller receives it, as with a single thread.</summary>
        [TestMethod]
        public void BugOnAnotherThread_ReachesTheCaller()
        {
            MeetingDeviceBus bus = new() { HasBug = true };
            using DeviceService service = new(CreateDevices(), bus, new FakeClock(), new GroupSendingOptions(2, false));

            Assert.ThrowsException(typeof(InvalidOperationException), () => service.CloseAll());
        }

        /// <summary>The threads are kept from one command to the next, even after a bug: they still help.</summary>
        [TestMethod]
        public void Threads_StillHelpAfterABug()
        {
            MeetingDeviceBus bus = new() { HasBug = true };
            using DeviceService service = new(CreateDevices(), bus, new FakeClock(), new GroupSendingOptions(3, false));
            Assert.ThrowsException(typeof(InvalidOperationException), () => service.CloseAll());
            bus.HasBug = false;
            int before = bus.OrderCount;

            Assert.IsTrue(service.CloseAll().IsComplete);

            Assert.AreEqual(before + 3, bus.OrderCount);
            Assert.AreEqual(3, bus.MostAtOnce);
        }

        /// <summary>
        /// A schedule and a person at the same moment share the threads. Both commands end, and nobody is forgotten.
        /// </summary>
        [TestMethod]
        public void TwoCommandsTogether_BothEnd()
        {
            MeetingDeviceBus bus = new();
            using DeviceService service = new(CreateDevices(), bus, new FakeClock(), new GroupSendingOptions(2, false));
            Thread other = new(() => service.OpenAll());
            other.Start();

            Assert.IsTrue(service.CloseAll().IsComplete);

            Assert.IsTrue(other.Join(5000));
            Assert.AreEqual(6, bus.OrderCount);
        }

        /// <summary>Each mode of the settings gives its way to send. An unknown one follows the default mode.</summary>
        [TestMethod]
        public void Mode_DecidesHowOrdersLeave()
        {
            GroupSendingOptions usual = GroupSendingOptions.For(TechnicalSettings.DefaultSendingMode);
            AssertOptions(usual.OrdersAtOnce, usual.UsesGroups, SendingMode.Unknown);
            AssertOptions(1, false, SendingMode.OneByOne);
            AssertOptions(4, false, SendingMode.SeveralAtOnce);
            AssertOptions(1, true, SendingMode.Group);
        }

        /// <summary>Zero order at once would never send anything.</summary>
        [TestMethod]
        public void Options_RefuseZero()
        {
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new GroupSendingOptions(0, false));
        }

        private static void AssertOptions(int ordersAtOnce, bool usesGroups, SendingMode mode)
        {
            GroupSendingOptions options = GroupSendingOptions.For(mode);

            Assert.AreEqual(ordersAtOnce, options.OrdersAtOnce);
            Assert.AreEqual(usesGroups, options.UsesGroups);
        }

        private static InMemoryDeviceRepository CreateDevices()
        {
            return new InMemoryDeviceRepository(
            [
                new Shutter(Bedroom, "Bedroom"),
                new Shutter(Office, "Office"),
                new Shutter(Kitchen, "Kitchen"),
            ]);
        }

        private static IDeviceService CreateService(RecordingGroupBus bus, FakeClock clock)
        {
            return new DeviceService(CreateDevices(), bus, clock, new GroupSendingOptions(1, true));
        }
    }
}
