using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Tests.TestDoubles;

namespace Shutters.Infrastructure.Tests
{
    [TestClass]
    public class UartDeviceNetworkTests
    {
        /// <summary>A device that never answers is asked twice, then reported alone.</summary>
        [TestMethod]
        public void SilentDevice_IsReportedAfterASecondReading()
        {
            Assert.AreEqual("0x00124B0000000002 ", ReadSilentIds(new FakeZigbeeModule() { SilentDevice = "2" }, 4));
        }

        /// <summary>
        /// Just after its start, the module does not know the motors yet and refuses the first readings. Nobody is
        /// reported, or every start would raise a false alarm.
        /// </summary>
        [TestMethod]
        public void ModuleNotReadyYet_RaisesNoFalseAlarm()
        {
            Assert.AreEqual("", ReadSilentIds(new FakeZigbeeModule() { EarlyReadings = 3 }, 6));
        }

        /// <summary>Each device is listed once with its type, even when two neighbors know it.</summary>
        [TestMethod]
        public void Scan_ListsEachDeviceOnce()
        {
            ScanResult result = Scan("00124B0000000001 shutter", "00124B0000000009 light", "00124B0000000001 shutter", "- 2");

            Assert.IsTrue(result.IsComplete);
            Assert.AreEqual(2, result.Devices.Length);
            Assert.AreEqual("0x00124B0000000009", result.Devices[1].Id.ToString());
            Assert.AreEqual("light", result.Devices[1].Type);
        }

        /// <summary>A line lost on the wire is noticed thanks to the number at the end.</summary>
        [TestMethod]
        public void Scan_WithALostLine_IsIncomplete()
        {
            ScanResult result = Scan("00124B0000000001 shutter", "- 2");

            Assert.IsFalse(result.IsComplete);
            Assert.AreEqual(1, result.Devices.Length);
        }

        /// <summary>Without the end, the box stops waiting and keeps what it has.</summary>
        [TestMethod]
        public void Scan_WithoutAnEnd_StopsWaiting()
        {
            ScanResult result = Scan("00124B0000000001 shutter");

            Assert.IsFalse(result.IsComplete);
            Assert.AreEqual(1, result.Devices.Length);
        }

        /// <summary>An older module does not know this request: the box goes on without the list.</summary>
        [TestMethod]
        public void Scan_RefusedByTheModule_IsIncomplete()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module))
            {
                module.Error = "BADREQ";
                Assert.IsFalse(bus.Scan().IsComplete);
            }
        }

        /// <summary>A module that does not answer must neither block the caller nor make it fail.</summary>
        [TestMethod]
        public void Scan_WithAMuteModule_IsIncomplete()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module))
            {
                module.IsMute = true;
                Assert.IsFalse(bus.Scan().IsComplete);
            }
        }

        /// <summary>
        /// Every message exchanged with the module is traced, at the level of the details: when something fails on the
        /// device, it is the only way to know which side is wrong.
        /// </summary>
        [TestMethod]
        public void Messages_AreTracedBothWays()
        {
            RecordingStatusDisplay display = new() { ShowsDetails = true };

            using (UartDeviceBus bus = CreateBus(new FakeZigbeeModule(), display))
            {
                bool isRead = false;
                bus.DevicesRead += (sender, e) => isRead = true;
                bus.Start();
                WaitUntil(() => isRead);

                Assert.StartsWith(
                    "UartDeviceBus Envoyé : HELLO 1 1\nUartDeviceBus Reçu : READY 1 1 00124B00000000F0\n"
                    + "UartDeviceBus Envoyé : READ 2 00124B0000000001\nUartDeviceBus Reçu : VALUE 2 100 S\n",
                    display.DebugMessages);
            }
        }

        /// <summary>
        /// Without the details, their text is not even built: it would cost time at every message, for nothing.
        /// </summary>
        [TestMethod]
        public void Messages_WithoutTheDetails_AreNotTraced()
        {
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = CreateBus(new FakeZigbeeModule(), display))
            {
                bool isRead = false;
                bus.DevicesRead += (sender, e) => isRead = true;
                bus.Start();
                WaitUntil(() => isRead);

                Assert.AreEqual("", display.DebugMessages);
            }
        }

        private static ScanResult Scan(params string[] foundLines)
        {
            FakeZigbeeModule module = new() { FoundLines = foundLines };

            using (UartDeviceBus bus = Start(module))
            {
                return bus.Scan();
            }
        }

        private static string ReadSilentIds(FakeZigbeeModule module, int expectedReadings)
        {
            using (UartDeviceBus bus = CreateBus(module))
            {
                string? silent = null;
                bus.DevicesRead += (sender, e) =>
                {
                    string ids = "";

                    foreach (DeviceId id in e.SilentIds)
                    {
                        ids += id.ToString() + " ";
                    }

                    silent = ids;
                };

                bus.Start();
                WaitUntil(() => silent != null);
                Assert.AreEqual(expectedReadings, module.ReadCount);
                return silent!;
            }
        }

        private static UartDeviceBus Start(FakeZigbeeModule module)
        {
            UartDeviceBus bus = CreateBus(module);
            bool isRead = false;
            bus.DevicesRead += (sender, e) => isRead = true;
            bus.Start();
            WaitUntil(() => isRead);
            return bus;
        }

        private static UartDeviceBus CreateBus(FakeZigbeeModule module, RecordingStatusDisplay? display = null)
        {
            InMemoryDeviceRepository devices = new([
                new Shutter(new DeviceId(0x00124B0000000001), "Bedroom"),
                new Shutter(new DeviceId(0x00124B0000000002), "Office"),
                new Light(new DeviceId(0x00124B0000000003), "Lamp")]);

            return new UartDeviceBus(
                module,
                devices,
                display ?? new RecordingStatusDisplay(),
                new RecordingErrorLog(),
                new ZigbeeModuleLinkOptions(200, 100, 20, 20, 400));
        }

        private static void WaitUntil(Condition condition)
        {
            for (int i = 0; i < 300 && !condition(); i++)
            {
                Thread.Sleep(10);
            }

            Assert.IsTrue(condition(), "Jamais arrivé.");
        }

        private delegate bool Condition();
    }
}
