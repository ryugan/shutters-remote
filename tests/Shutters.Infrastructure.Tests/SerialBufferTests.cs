using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>
    /// The reception buffer of nanoFramework loses bytes that arrive while it is read: four orders at once lost two
    /// answers on the emulated chip. Its real race is in native code, so <see cref="FlawedSerialPort"/> replays what
    /// the box then receives, under the real link and the real dialogue.
    /// </summary>
    [TestClass]
    public class SerialBufferTests
    {
        private const string OtherLine = "STATE 00124B0000000009 50 C";

        private static readonly DeviceId Bedroom = new(0x00124B0000000001);
        private static readonly DeviceId Office = new(0x00124B0000000002);
        private static readonly DeviceId Kitchen = new(0x00124B0000000003);

        /// <summary>
        /// The fault itself, without the dialogue. Two answers of the same length, the second one arriving during the
        /// reading of the first: the box used to read the first one twice.
        /// </summary>
        [TestMethod]
        public void AnswerArrivingDuringAReading_IsNotReplacedByTheOldOne()
        {
            FakeZigbeeModule module = new();
            FlawedSerialPort port = new(module) { LineBefore = ZigbeeModuleFrame.Encode("OK 152") };
            SerialByteLink link = CreateLink(port);

            module.Send("OK 154");

            Assert.AreEqual("OK 152, OK 154, ", ReadAll(link));
        }

        /// <summary>
        /// The box never empties the buffer: one byte always stays, so that the positions never go back to 0. Alone,
        /// this byte is not announced.
        /// </summary>
        [TestMethod]
        public void LastByte_StaysInThePort()
        {
            FakeZigbeeModule module = new();
            FlawedSerialPort port = new(module);
            SerialByteLink link = CreateLink(port);
            byte[] buffer = new byte[64];
            byte[] frame = ZigbeeModuleFrame.Encode("OK 1");

            module.Send("OK 1");

            Assert.AreEqual(frame.Length - 1, link.Read(buffer));
            Assert.AreEqual(0, link.Read(buffer));
            Assert.AreEqual(1, port.BytesToRead);
        }

        /// <summary>
        /// One order at a time, and each answer arrives during the reading of another line, the first "READY"
        /// included. The dialogue starts at the first try and no order fails.
        /// </summary>
        [TestMethod]
        public void OneByOne_LosesNoAnswer()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module, CreateBusyPort(module), new RecordingStatusDisplay(), 1, false))
            {
                bus.Close(Bedroom);
                bus.GoTo(Office, new Position(30));
                bus.Stop(Kitchen);

                Assert.AreEqual(100, bus.ReadState(Bedroom).Position!.Percent);
                Assert.AreEqual("CLOSE 1, GOTO 2 30, STOP 3, ", module.Orders);
                Assert.AreEqual(1, module.HelloCount);
            }
        }

        /// <summary>The mode that showed the fault: three orders wait together, and each one gets its answer.</summary>
        [TestMethod]
        public void SeveralAtOnce_LosesNoAnswer()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module, CreateBusyPort(module), new RecordingStatusDisplay(), 3, false))
            {
                DeviceId[] ids = [Bedroom, Office, Kitchen];
                int successCount = 0;
                object successLock = new();
                Thread[] orders = new Thread[ids.Length];

                for (int i = 0; i < orders.Length; i++)
                {
                    DeviceId id = ids[i];
                    orders[i] = new Thread(() =>
                    {
                        try
                        {
                            bus.Close(id);
                        }
                        catch (DeviceCommandException)
                        {
                            return;
                        }

                        lock (successLock)
                        {
                            successCount++;
                        }
                    });
                    orders[i].Start();
                }

                foreach (Thread order in orders)
                {
                    order.Join();
                }

                Assert.AreEqual(3, successCount);
                Assert.AreEqual(1, module.HelloCount);
            }
        }

        /// <summary>The answers to the requests to join a group, then the one to its order, all arrive.</summary>
        [TestMethod]
        public void Group_LosesNoAnswer()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = Start(module, CreateBusyPort(module), display, 1, true))
            {
                WaitUntil(() => display.AllMessages.Contains("prêt : 3 appareils"));

                bus.SendToGroup(bus.FindGroup([Bedroom, Office, Kitchen]), DeviceOrderType.Close, null);

                Assert.AreEqual("GCLOSE, ", module.GroupOrders);
                Assert.AreEqual(1, module.HelloCount);
            }
        }

        /// <summary>
        /// The position said right after an answer is the one kept. An old one in its place would stay until the next
        /// order, and nothing would tell.
        /// </summary>
        [TestMethod]
        public void PositionBehindAnotherOne_IsTheOneKept()
        {
            FakeZigbeeModule module = new();
            FlawedSerialPort port = new(module);

            using (UartDeviceBus bus = Start(module, port, new RecordingStatusDisplay(), 1, false))
            {
                string positions = "";
                bus.StateChanged += (sender, e) => positions += e.MotorState.Position!.Percent.ToString() + ", ";
                port.LineBefore = ZigbeeModuleFrame.Encode("STATE 00124B0000000001 40 C");

                module.Send("STATE 00124B0000000001 20 C");

                WaitUntil(() => positions.Length >= 8);
                Assert.AreEqual("40, 20, ", positions);
            }
        }

        /// <summary>
        /// The other fault, much rarer: bytes that are never counted, and every answer comes one line late from then
        /// on. Only a port opened again repairs it. One order fails, then the box finds its module again by itself.
        /// </summary>
        [TestMethod]
        public void LinkLateForever_IsOpenedAgain()
        {
            FakeZigbeeModule module = new();
            FlawedSerialPort port = new(module);

            using (UartDeviceBus bus = Start(module, port, new RecordingStatusDisplay(), 1, false))
            {
                port.ForgetsToCountOnce = true;
                Assert.ThrowsException(typeof(DeviceCommandException), () => bus.Close(Bedroom));

                WaitUntil(() => module.ReadCount == 6);
                bus.Open(Bedroom);

                Assert.AreEqual("CLOSE 1, OPEN 1, ", module.Orders);
            }
        }

        private static FlawedSerialPort CreateBusyPort(FakeZigbeeModule module)
        {
            return new FlawedSerialPort(module) { LineBefore = ZigbeeModuleFrame.Encode(OtherLine) };
        }

        private static SerialByteLink CreateLink(FlawedSerialPort port)
        {
            return new SerialByteLink(port, new SerialLinkOptions("COM2", 2, 1), new RecordingSerialPins());
        }

        private static string ReadAll(SerialByteLink link)
        {
            ZigbeeModuleFrameReader reader = new();
            byte[] buffer = new byte[64];
            string contents = "";

            for (int call = 0; call < 5; call++)
            {
                int count = link.Read(buffer);

                for (int i = 0; i < count; i++)
                {
                    string? content = reader.Add(buffer[i]);
                    contents += content == null ? "" : content + ", ";
                }
            }

            return contents;
        }

        /// <summary>Returns once the three devices were read.</summary>
        private static UartDeviceBus Start(FakeZigbeeModule module, FlawedSerialPort port, RecordingStatusDisplay display, int requestsAtOnce, bool usesGroups)
        {
            InMemoryDeviceRepository devices = new([new Shutter(Bedroom, "Bedroom"), new Shutter(Office, "Office"), new Shutter(Kitchen, "Kitchen")]);
            UartDeviceBus bus = new(
                CreateLink(port),
                devices,
                display,
                new RecordingErrorLog(),
                new ZigbeeModuleLinkOptions(300, 100, 20),
                requestsAtOnce,
                usesGroups ? new ZigbeeGroups(devices.GetAll(), [], display) : null);
            bool isRead = false;
            bus.DevicesRead += (sender, e) => isRead = true;
            bus.Start();

            try
            {
                WaitUntil(() => isRead);
            }
            catch (Exception)
            {
                // Otherwise its threads run for ever, and so does the whole run of the tests.
                bus.Dispose();
                throw;
            }

            return bus;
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
