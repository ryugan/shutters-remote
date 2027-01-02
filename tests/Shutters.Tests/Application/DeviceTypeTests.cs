using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    /// <summary>
    /// What every type of device does, one test per type on the same checks, then what only one type does. A new type
    /// adds its own two tests here.
    /// </summary>
    [TestClass]
    public class DeviceTypeTests
    {
        private static readonly DeviceId First = new(1);
        private static readonly DeviceId Second = new(2);

        /// <summary>The common orders, for a shutter.</summary>
        [TestMethod]
        public void Shutter_ObeysTheCommonOrders()
        {
            AssertObeysTheCommonOrders(CreateShutter());
        }

        /// <summary>The common orders, for a light: open is full brightness and close is off.</summary>
        [TestMethod]
        public void Light_ObeysTheCommonOrders()
        {
            AssertObeysTheCommonOrders(CreateLight());
        }

        /// <summary>A shutter that stops on its way may have met an obstacle: it is reported.</summary>
        [TestMethod]
        public void Shutter_StoppedOnTheWay_IsReported()
        {
            Assert.AreEqual("Device 40/0, ", StopOnTheWay(CreateShutter()));
        }

        /// <summary>
        /// Nothing can hold a light. Someone dimmed it by hand, and looking for an obstacle would make no sense.
        /// </summary>
        [TestMethod]
        public void Light_StoppedOnTheWay_IsNotReported()
        {
            Assert.AreEqual("", StopOnTheWay(CreateLight()));
        }

        /// <summary>One group can hold both types, and the order reaches both.</summary>
        [TestMethod]
        public void MixedGroup_MovesTheShutterAndTheLight()
        {
            Shutter shutter = new(First, "Bedroom");
            Light light = new(Second, "Lamp");
            SpyDeviceBus bus = new(new RecordingDeviceBus());
            IDeviceService service = new DeviceService(new InMemoryDeviceRepository([shutter, light]), bus, new FakeClock());

            GroupCommandResultDto result = new DeviceGroupService(
                new StubDeviceGroupRepository(new DeviceGroup("Upstairs", [shutter, light])),
                service).Close("Upstairs");

            Assert.IsTrue(result.IsComplete);
            Assert.AreEqual("Close 1, Close 2, ", bus.Orders);
        }

        /// <summary>
        /// "*" in a scenario means every type of device: "Good night" closes the shutter and switches the light off. Only
        /// "except" or a group leaves one of them alone.
        /// </summary>
        [TestMethod]
        public void ScenarioForEveryone_MovesEveryType()
        {
            SpyDeviceBus bus = new(new RecordingDeviceBus());
            InMemoryDeviceRepository devices = new([new Shutter(First, "Bedroom"), new Light(Second, "Lamp")]);
            JsonScenarioRepository scenarios = new(
                new StubConfigurationSource("{\"schemaVersion\":1,\"scenarios\":[{\"name\":\"Good night\",\"actions\":[{\"target\":\"*\",\"do\":\"close\"}]}]}"),
                devices,
                new StubDeviceGroupRepository(new DeviceGroup("Upstairs", devices.GetAll())),
                new RecordingStatusDisplay());

            GroupCommandResultDto result = new ScenarioService(
                scenarios,
                devices,
                new DeviceService(devices, bus, new FakeClock())).Run("Good night");

            Assert.IsTrue(result.IsComplete);
            Assert.AreEqual("Close 1, Close 2, ", bus.Orders);
        }

        private static void AssertObeysTheCommonOrders(Device device)
        {
            SpyDeviceBus bus = new(new RecordingDeviceBus() { State = DeviceState.At(new Position(90), DeviceMovement.Stopped) });
            IDeviceService service = CreateService(bus, device);

            service.Open(First);
            service.Close(First);
            service.Stop(First);
            service.GoTo(First, new Position(45));
            service.GoToFavorite(First);
            service.Raise(First, new MoveStep(20));
            service.Lower(First, new MoveStep(20));

            Assert.AreEqual("Open 1, Close 1, Stop 1, GoTo 45 1, GoTo 30 1, GoTo 100 1, GoTo 70 1, ", bus.Orders);
        }

        private static string StopOnTheWay(Device device)
        {
            RecordingDeviceBus bus = new();
            IDeviceService service = CreateService(bus, device);
            BlockedShutterRecorder recorder = new(service);
            bus.Signal(First, DeviceState.At(Position.Open, DeviceMovement.Stopped));

            service.Close(First);
            bus.Signal(First, DeviceState.At(new Position(40), DeviceMovement.Stopped));

            return recorder.Alerts;
        }

        private static Device CreateShutter()
        {
            return new Shutter(First, "Device", "", new Position(30));
        }

        private static Device CreateLight()
        {
            return new Light(First, "Device", "", new Position(30));
        }

        private static IDeviceService CreateService(IDeviceBus bus, Device device)
        {
            return new DeviceService(
                new InMemoryDeviceRepository([device]),
                bus,
                new FakeClock());
        }
    }
}
