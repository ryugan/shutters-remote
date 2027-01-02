using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Application.Implementations;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>The real link code against a fake Zigbee module. The delays are shortened, not removed.</summary>
    [TestClass]
    public class UartDeviceBusTests
    {
        private const string Address1 = "00124B0000000001";
        private const int ReplyTimeout = 300;

        private static readonly DeviceId Bedroom = new(0x00124B0000000001);
        private static readonly DeviceId Office = new(0x00124B0000000002);
        private static readonly DeviceId Kitchen = new(0x00124B0000000003);

        /// <summary>
        /// At startup the box says hello, then asks each configured shutter for its state, and signals the answers.
        /// </summary>
        [TestMethod]
        public void Start_SaysHelloThenReadsEveryDevice()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = CreateBus(module, display))
            {
                StateChangeRecorder recorder = new(bus);
                bus.Start();
                WaitUntil(() => recorder.Count == 3, "3 states");

                Assert.AreEqual(1, module.HelloCount);
                Assert.AreEqual(3, module.ReadCount);
                Assert.AreEqual(100, recorder.Last!.Position.Percent);
                Assert.AreEqual("Module Zigbee connecté, réseau 00124B00000000F0.\n", display.AllMessages);
            }
        }

        /// <summary>
        /// The four orders leave with the words, the address and the position that the protocol describes.
        /// </summary>
        [TestMethod]
        public void Orders_AreWrittenAsTheProtocolSays()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                bus.Open(Bedroom);
                bus.Close(Office);
                bus.Stop(Kitchen);
                bus.GoTo(Bedroom, new Position(33));

                // HELLO is request 1, the three first readings are 2 to 4, the orders 5 to 8.
                Assert.AreEqual("GOTO 8 " + Address1 + " 33", module.LastRequest);
                Assert.AreEqual("OPEN 1, CLOSE 2, STOP 3, GOTO 1 33, ", module.Orders);
            }
        }

        /// <summary>
        /// Each letter of the protocol gives its movement, and "?" stays unknown instead of becoming a position.
        /// </summary>
        [TestMethod]
        public void ReadState_TranslatesThePositionAndTheMovement()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                AssertRead(bus, module, "0 S", 0, DeviceMovement.Stopped);
                AssertRead(bus, module, "42 O", 42, DeviceMovement.Opening);
                AssertRead(bus, module, "100 C", 100, DeviceMovement.Closing);
                AssertRead(bus, module, "7 ?", 7, DeviceMovement.Unknown);

                module.Value = "? O";
                DeviceState state = bus.ReadState(Bedroom);
                Assert.IsFalse(state.HasKnownPosition);
                Assert.IsTrue(state.Movement == DeviceMovement.Opening);
            }
        }

        /// <summary>
        /// Each error of the module becomes the cause that will be explained to the user. After "REFUSED" comes the
        /// Zigbee status, in hexadecimal, when the motor itself has refused.
        /// </summary>
        [TestMethod]
        public void Errors_BecomeCauses()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                AssertError(bus, module, "UNREACH", ErrorCode.DeviceUnreachable);
                AssertError(bus, module, "NONET", ErrorCode.NetworkUnavailable);
                AssertError(bus, module, "BADREQ", ErrorCode.Unexpected);
                AssertError(bus, module, "REFUSED", ErrorCode.DeviceRefused);
                AssertError(bus, module, "REFUSED 87", ErrorCode.DeviceRefused);
                AssertError(bus, module, "REFUSED 81", ErrorCode.DeviceNotSupported);
                AssertError(bus, module, "REFUSED C0", ErrorCode.DeviceFault);
                AssertError(bus, module, "SOMETHING", ErrorCode.Unexpected);

                // An error is an answer: the link is fine and the next order leaves normally.
                module.Error = "";
                bus.Open(Bedroom);
                Assert.AreEqual(1, module.HelloCount);
            }
        }

        /// <summary>
        /// The module does not answer at startup: an order fails at once instead of waiting, and is never sent. When
        /// the module comes back, even without restarting, the link recovers by itself.
        /// </summary>
        [TestMethod]
        public void MuteModule_FailsAtOnceAndRecoversByItself()
        {
            FakeZigbeeModule module = new() { IsMute = true };
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = CreateBus(module, display))
            {
                bus.Start();
                WaitUntil(() => module.HelloCount >= 3, "several hellos");
                AssertFails(bus, ErrorCode.ModuleUnreachable);
                Assert.AreEqual(0, module.OrderCount);

                // Said once, not at every try. The link is opened again once too.
                Assert.AreEqual("Module Zigbee : pas de réponse.\n", display.AllMessages);
                Assert.AreEqual(1, module.CloseCount);

                module.IsMute = false;
                WaitUntil(() => module.ReadCount == 3, "readings after the recovery");
                bus.Open(Bedroom);
                Assert.AreEqual("OPEN 1, ", module.Orders);
            }
        }

        /// <summary>
        /// One damaged answer in the middle of "close everything": this shutter is reported, its order is not sent
        /// again because it may have been carried out, and the others close.
        /// </summary>
        [TestMethod]
        public void LostReply_FailsOneDeviceAndTheGroupGoesOn()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                IDeviceService service = new DeviceService(CreateDevices(), bus, new FakeClock());
                module.LostReplies = 1;

                GroupCommandResultDto result = service.CloseAll();

                Assert.AreEqual("CLOSE 1, CLOSE 2, CLOSE 3, ", module.Orders);
                Assert.AreEqual(1, result.Failures.Length);
                Assert.AreEqual("Bedroom", result.Failures[0].Device.Name);
                Assert.IsTrue(result.Failures[0].Code == ErrorCode.DeviceUnreachable);
                Assert.AreEqual(2, module.HelloCount);
            }
        }

        /// <summary>
        /// The module dies in the middle of a group. Only the first shutter waits for the delay: the others fail at
        /// once, so that ten shutters do not take ten delays.
        /// </summary>
        [TestMethod]
        public void ModuleLostDuringAGroup_WaitsOnlyOnce()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                IDeviceService service = new DeviceService(CreateDevices(), bus, new FakeClock());
                module.IsMute = true;

                DateTime start = DateTime.UtcNow;
                GroupCommandResultDto result = service.CloseAll();
                TimeSpan duration = DateTime.UtcNow - start;

                Assert.AreEqual(3, result.Failures.Length);
                Assert.IsTrue(result.Failures[0].Code == ErrorCode.ModuleUnreachable);
                Assert.AreEqual("CLOSE 1, ", module.Orders);
                Assert.IsTrue(duration.TotalMilliseconds < 2 * ReplyTimeout, duration.ToString());
            }
        }

        /// <summary>
        /// The module restarts on its own: it has forgotten everything, so the box says hello and reads all again.
        /// </summary>
        [TestMethod]
        public void Boot_StartsTheDialogueAgain()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.SendRaw("ets Jun  8 2026 rst:0x1\r\n");
                module.Send("BOOT");
                WaitUntil(() => module.ReadCount == 6, "readings after the restart");

                Assert.AreEqual(2, module.HelloCount);
            }
        }

        /// <summary>
        /// The module restarts instead of answering: the order fails without waiting for the whole delay.
        /// </summary>
        [TestMethod]
        public void BootDuringAnOrder_FailsItAtOnce()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.RebootsOnNextRequest = true;
                DateTime start = DateTime.UtcNow;
                AssertFails(bus, ErrorCode.DeviceUnreachable);
                TimeSpan duration = DateTime.UtcNow - start;

                Assert.IsTrue(duration.TotalMilliseconds < ReplyTimeout, duration.ToString());
                WaitUntil(() => module.ReadCount == 6, "readings after the restart");
                Assert.AreEqual("OPEN 1, ", module.Orders);
            }
        }

        /// <summary>
        /// A module with another version of the protocol could misunderstand an order: nothing is sent to it.
        /// </summary>
        [TestMethod]
        public void AnotherVersion_ReceivesNoOrder()
        {
            FakeZigbeeModule module = new() { Version = "2" };
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = CreateBus(module, display))
            {
                bus.Start();
                WaitUntil(() => module.HelloCount >= 3, "several hellos");

                AssertFails(bus, ErrorCode.ModuleUnreachable);
                Assert.AreEqual(0, module.OrderCount + module.ReadCount);
                Assert.AreEqual("Module Zigbee : protocole 2 non pris en charge, attendu 1.\n", display.AllMessages);
            }
        }

        /// <summary>
        /// While the module cannot be used, the box tries again at a steady pace. Without the pause it would flood the
        /// module and keep the processor busy for nothing.
        /// </summary>
        [TestMethod]
        public void Retries_KeepAPauseBetweenThem()
        {
            FakeZigbeeModule module = new() { Version = "2" };

            using (UartDeviceBus bus = CreateBus(module, new RecordingStatusDisplay()))
            {
                bus.Start();
                Thread.Sleep(200);

                // One try every 20 ms at most.
                Assert.IsTrue(module.HelloCount <= 11, module.HelloCount.ToString());
            }
        }

        /// <summary>
        /// An order gets no answer because the module has restarted and its BOOT was lost. Its READY shows that it is
        /// back: the shutters are read again, since anything may have moved meanwhile.
        /// </summary>
        [TestMethod]
        public void HelloAfterALostReply_ReadsTheDevicesAgain()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.LostReplies = 1;
                AssertFails(bus, ErrorCode.DeviceUnreachable);
                WaitUntil(() => module.ReadCount == 6, "readings after the hello");
            }
        }

        /// <summary>
        /// Without a Zigbee network there is nothing to read. Once the module has joined one, the box reads all.
        /// </summary>
        [TestMethod]
        public void Network_IsAwaitedBeforeReadingTheDevices()
        {
            FakeZigbeeModule module = new() { Network = "-" };
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = CreateBus(module, display))
            {
                bus.Start();
                WaitUntil(() => display.Count == 1, "the first message");
                Thread.Sleep(50);
                Assert.AreEqual(0, module.ReadCount);
                Assert.AreEqual("Module Zigbee connecté, aucun réseau.\n", display.AllMessages);

                module.Send("NET " + FakeZigbeeModule.DefaultNetwork);
                WaitUntil(() => module.ReadCount == 3, "readings after joining");
                Assert.AreEqual("Module Zigbee connecté, réseau 00124B00000000F0.", display.LastMessage);

                // Another change of network: what was read before may be wrong.
                module.Send("NET " + FakeZigbeeModule.DefaultNetwork);
                WaitUntil(() => module.ReadCount == 6, "readings after the change");
            }
        }

        /// <summary>Someone uses the wall remote: the module says it by itself, and the box follows.</summary>
        [TestMethod]
        public void State_IsSignalledWithoutAnyRequest()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                IDeviceService service = new DeviceService(CreateDevices(), bus, new FakeClock());

                module.Send("STATE " + Address1 + " 71 C");
                WaitUntil(() => service.GetKnownState(Bedroom).HasKnownPosition, "the state");

                Assert.AreEqual(71, service.GetKnownState(Bedroom).Position.Percent);
                Assert.IsTrue(service.GetKnownState(Bedroom).Movement == DeviceMovement.Closing);
            }
        }

        /// <summary>
        /// The order is accepted, then nothing comes. Asking the shutter settles it: stopped elsewhere is reported,
        /// still moving or not known yet is not, and neither is a shutter that has arrived.
        /// </summary>
        [TestMethod]
        public void NothingAfterAnOrder_IsSettledByAReading()
        {
            Assert.AreEqual("Bedroom 40/0, ", CloseThenRead("40 S"));
            Assert.AreEqual("Bedroom 100/0 never moved, ", CloseThenRead("100 S"));
            Assert.AreEqual("", CloseThenRead("0 S"));
            Assert.AreEqual("", CloseThenRead("40 C"));
            Assert.AreEqual("", CloseThenRead("40 ?"));
        }

        /// <summary>
        /// The shutter does not even answer the reading: it is unreachable, which is not the same as blocked. The
        /// order is not forgotten: when the shutter answers again, stopped too early, it is reported.
        /// </summary>
        [TestMethod]
        public void NoAnswerToTheReading_IsUnreachableAndNotBlocked()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                IDeviceService service = new DeviceService(CreateDevices(), bus, new FakeClock());
                BlockedShutterRecorder recorder = new(service);
                service.Close(Bedroom);
                module.Error = "UNREACH";

                try
                {
                    service.ReadState(Bedroom);
                    Assert.IsTrue(false, "La lecture aurait dû échouer.");
                }
                catch (DeviceCommandException error)
                {
                    Assert.IsTrue(error.Code == ErrorCode.DeviceUnreachable);
                }

                Assert.AreEqual("", recorder.Alerts);

                module.Error = "";
                module.Value = "40 S";
                service.ReadState(Bedroom);
                WaitUntil(() => recorder.Alerts.Length > 0, "the alert");
                Assert.AreEqual("Bedroom 40/0, ", recorder.Alerts);
            }
        }

        /// <summary>
        /// Frames that are correct lines but make no sense are ignored and counted: a wrong position must never become
        /// a known one. A type added by a later version is ignored without a word.
        /// </summary>
        [TestMethod]
        public void MeaninglessFrames_AreIgnored()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();
            string[] frames =
            [
                "STATE " + Address1 + " 101 S",
                "STATE " + Address1 + " 255 S",
                "STATE " + Address1 + " -1 S",
                "STATE " + Address1 + " 50 X",
                "STATE " + Address1 + " 50",
                "STATE " + Address1 + "  S",
                "STATE 0000000000000000 50 S",
                "STATE 1234 50 S",
                "NET 1234",
                "BOOT 1",
                "OK",
                "OK 0",
                "OK 256",
                "VALUE x 50 S",
            ];

            using (UartDeviceBus bus = StartBus(module, display))
            {
                StateChangeRecorder recorder = new(bus);

                foreach (string frame in frames)
                {
                    module.Send(frame);
                }

                module.Send("FUTURE 1 2 3");
                module.Send("STATE " + Address1 + " 50 S");
                WaitUntil(() => recorder.Count > 0, "the valid state");

                Assert.AreEqual(1, recorder.Count);
                Assert.AreEqual(50, recorder.Last!.Position.Percent);
                Assert.AreEqual("Trames ignorées : " + frames.Length.ToString() + ".", display.LastMessage);
                Assert.AreEqual(1, module.HelloCount);
            }
        }

        /// <summary>An answer that comes after its delay must not be taken for the answer to the next order.</summary>
        [TestMethod]
        public void LateReply_IsNotTakenForTheNextOne()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.LostReplies = 2;
                AssertFails(bus, ErrorCode.DeviceUnreachable);

                module.FrameOnNextOrder = "OK " + module.LastOrderNumber;
                AssertFails(bus, ErrorCode.DeviceUnreachable);
            }
        }

        /// <summary>
        /// The shutter starts moving right after the module has read it. The newer state wins over the answer.
        /// </summary>
        [TestMethod]
        public void StateRightAfterAReading_Wins()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.Value = "100 S";
                module.FrameAfterValue = "STATE " + Address1 + " 90 C";

                bus.ReadState(Bedroom);
                IDeviceService service = new DeviceService(CreateDevices(), bus, new FakeClock());
                service.ReadState(Bedroom);
                Thread.Sleep(50);

                Assert.AreEqual(90, service.GetKnownState(Bedroom).Position.Percent);
            }
        }

        /// <summary>
        /// The module answers but reaches no shutter any more. Once each one has failed in a row, the cause is no
        /// longer one shutter: the radio is stuck, or the power of all of them is off.
        /// </summary>
        [TestMethod]
        public void EveryDeviceUnreachable_IsReportedAsACommonCause()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.Error = "UNREACH";
                AssertFails(bus, Bedroom, ErrorCode.DeviceUnreachable);
                AssertFails(bus, Bedroom, ErrorCode.DeviceUnreachable);
                AssertFails(bus, Office, ErrorCode.DeviceUnreachable);
                AssertFails(bus, Kitchen, ErrorCode.NoDeviceReachable);
                AssertFails(bus, Bedroom, ErrorCode.NoDeviceReachable);

                // One shutter answers again: the others are judged one by one again.
                module.Error = "";
                bus.Open(Bedroom);
                module.Error = "UNREACH";
                AssertFails(bus, Kitchen, ErrorCode.DeviceUnreachable);
            }
        }

        /// <summary>
        /// Any word from a shutter proves that the radio works: a refusal by the motor, or a move made with the wall
        /// remote. A refusal by the module itself proves nothing.
        /// </summary>
        [TestMethod]
        public void AnyWordFromADevice_ProvesThatTheRadioWorks()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                StateChangeRecorder recorder = new(bus);

                FailTwoDevices(bus, module);
                module.Error = "REFUSED 87";
                AssertFails(bus, Kitchen, ErrorCode.DeviceRefused);
                module.Error = "UNREACH";
                AssertFails(bus, Kitchen, ErrorCode.DeviceUnreachable);

                FailTwoDevices(bus, module);
                module.Send("STATE " + Address1 + " 71 C");
                WaitUntil(() => recorder.Count == 1, "the state");
                AssertFails(bus, Kitchen, ErrorCode.DeviceUnreachable);

                FailTwoDevices(bus, module);
                module.Error = "REFUSED";
                AssertFails(bus, Kitchen, ErrorCode.DeviceRefused);
                module.Error = "UNREACH";
                AssertFails(bus, Kitchen, ErrorCode.NoDeviceReachable);
            }
        }

        /// <summary>
        /// Just after a start the module does not know the motors yet, and answers UNREACH to the first readings. That
        /// must not look like a dead radio at the first order.
        /// </summary>
        [TestMethod]
        public void FirstReadings_DoNotCountAsUnreachable()
        {
            FakeZigbeeModule module = new() { Error = "UNREACH" };

            using (UartDeviceBus bus = CreateBus(module, new RecordingStatusDisplay()))
            {
                bus.Start();
                WaitUntil(() => module.ReadCount == 3, "the first readings");
                Thread.Sleep(20);

                AssertFails(bus, Bedroom, ErrorCode.DeviceUnreachable);
            }
        }

        /// <summary>
        /// Two threads give an order at the same time, for example Alexa and the button. The second one waits for the
        /// answer to the first: the module only handles one request at a time.
        /// </summary>
        [TestMethod]
        public void TwoThreads_NeverSendTwoRequestsAtOnce()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                module.LostReplies = 1;
                Thread first = new(() => bus.Open(Bedroom));
                Thread second = new(() => bus.Open(Office));
                first.Start();
                WaitUntil(() => module.OrderCount == 1, "the first order");
                second.Start();
                Thread.Sleep(50);
                Assert.AreEqual(1, module.OrderCount);

                module.Send("OK " + module.LastOrderNumber);
                WaitUntil(() => module.OrderCount == 2, "the second order");
                first.Join();
                second.Join();
                Assert.AreEqual("OPEN 1, OPEN 2, ", module.Orders);
            }
        }

        /// <summary>
        /// Request numbers go from 1 to 255, then start again: 0 and 256 do not exist in the protocol.
        /// </summary>
        [TestMethod]
        public void RequestNumbers_StartAgainAfter255()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                while (!module.LastRequest.StartsWith("STOP 255 "))
                {
                    bus.Stop(Bedroom);
                }

                bus.Stop(Bedroom);
                Assert.AreEqual("STOP 1 " + Address1, module.LastRequest);
            }
        }

        /// <summary>
        /// The cable is pulled out, then plugged in again. The exceptions of the serial port must not kill the link:
        /// orders fail with a cause, then work again. The console says it once, not at every try.
        /// </summary>
        [TestMethod]
        public void BrokenLink_FailsThenRecovers()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = StartBus(module, display))
            {
                module.IsBroken = true;
                AssertFails(bus, ErrorCode.ModuleUnreachable);
                Thread.Sleep(200);

                // Connected, then broken wire in both directions, then no answer.
                Assert.AreEqual(4, display.Count, display.AllMessages);

                module.IsBroken = false;
                WaitUntil(() => module.ReadCount == 6, "readings after the repair");
                bus.Open(Bedroom);
                Assert.AreEqual("OPEN 1, ", module.Orders);
            }
        }

        /// <summary>
        /// Only the sending fails. Without its own message, it would look like a module that does not answer. It is
        /// said once, and again after a repair.
        /// </summary>
        [TestMethod]
        public void FailedSending_IsNotTakenForASilence()
        {
            const string Message = "Envoi au module Zigbee en erreur : câble débranché";
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = StartBus(module, display))
            {
                module.IsWriteFailing = true;
                AssertFails(bus, ErrorCode.ModuleUnreachable);
                Thread.Sleep(200);
                Assert.AreEqual(1, Count(display.AllMessages, Message));

                module.IsWriteFailing = false;
                WaitUntil(() => module.ReadCount == 6, "readings after the repair");
                module.IsWriteFailing = true;
                AssertFails(bus, ErrorCode.ModuleUnreachable);
                Assert.AreEqual(2, Count(display.AllMessages, Message));
            }
        }

        /// <summary>
        /// A bug while a state is handled is recorded as a bug, not reported as a cable problem, and the following
        /// states still arrive.
        /// </summary>
        [TestMethod]
        public void BugWhileHandlingAState_IsRecordedAndTheLinkGoesOn()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();
            RecordingErrorLog errors = new();

            using (UartDeviceBus bus = CreateBus(module, display, errors))
            {
                bool isFirst = true;
                int count = 0;
                bus.StateChanged += (sender, e) =>
                {
                    if (isFirst)
                    {
                        isFirst = false;
                        throw new InvalidOperationException("bogue");
                    }

                    count++;
                };
                bus.Start();
                WaitUntil(() => count == 2, "the states after the bug");

                Assert.AreEqual("UartDeviceBus : bogue, ", errors.Errors);
                Assert.AreEqual("Module Zigbee connecté, réseau 00124B00000000F0.\n", display.AllMessages);
            }
        }

        /// <summary>
        /// A bug in the thread that keeps the dialogue open would leave the box without its shutters until someone
        /// unplugs it. It is recorded, and the thread goes on: the module is found when it comes back.
        /// </summary>
        [TestMethod]
        public void BugWhileKeepingTheDialogue_IsRecordedAndTheModuleIsFoundAgain()
        {
            FakeZigbeeModule module = new() { IsMute = true };
            RecordingStatusDisplay display = new() { ThrowsOnNextMessage = true };
            RecordingErrorLog errors = new();

            using (UartDeviceBus bus = CreateBus(module, display, errors))
            {
                bus.Start();
                WaitUntil(() => errors.Errors.Length > 0, "the recorded bug");
                Assert.AreEqual("UartDeviceBus : bogue, ", errors.Errors);

                module.IsMute = false;
                WaitUntil(() => module.ReadCount == 3, "readings after the bug");
            }
        }

        /// <summary>Returns the alerts given when the shutter, open at first, answers this to the reading.</summary>
        private static string CloseThenRead(string value)
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartBus(module))
            {
                IDeviceService service = new DeviceService(CreateDevices(), bus, new FakeClock());
                BlockedShutterRecorder recorder = new(service);
                service.ReadState(Bedroom);
                Thread.Sleep(20);
                service.Close(Bedroom);
                module.Value = value;

                service.ReadState(Bedroom);
                Thread.Sleep(50);
                return recorder.Alerts;
            }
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

        private static UartDeviceBus CreateBus(FakeZigbeeModule module, RecordingStatusDisplay display, RecordingErrorLog? errors = null)
        {
            return new UartDeviceBus(module, CreateDevices(), display, errors ?? new RecordingErrorLog(), new ZigbeeModuleLinkOptions(ReplyTimeout, 100, 20));
        }

        /// <summary>Returns once the first readings are done, so that a test only sees its own traffic.</summary>
        private static UartDeviceBus StartBus(FakeZigbeeModule module, RecordingStatusDisplay? display = null)
        {
            UartDeviceBus bus = CreateBus(module, display ?? new RecordingStatusDisplay());
            StateChangeRecorder recorder = new(bus);
            bus.Start();
            WaitUntil(() => recorder.Count == 3, "the first readings");
            Thread.Sleep(20);
            return bus;
        }

        private static void AssertRead(UartDeviceBus bus, FakeZigbeeModule module, string value, int percent, DeviceMovement movement)
        {
            module.Value = value;
            DeviceState state = bus.ReadState(Bedroom);
            Assert.AreEqual(percent, state.Position.Percent, value);
            Assert.AreEqual((int)movement, (int)state.Movement, value);
        }

        private static void AssertError(UartDeviceBus bus, FakeZigbeeModule module, string error, ErrorCode code)
        {
            module.Error = error;
            AssertFails(bus, code);
        }

        private static void FailTwoDevices(UartDeviceBus bus, FakeZigbeeModule module)
        {
            module.Error = "UNREACH";
            AssertFails(bus, Bedroom);
            AssertFails(bus, Office);
        }

        private static int Count(string text, string searched)
        {
            int count = 0;

            for (int i = text.IndexOf(searched); i >= 0; i = text.IndexOf(searched, i + searched.Length))
            {
                count++;
            }

            return count;
        }

        private static void AssertFails(UartDeviceBus bus, DeviceId id)
        {
            Assert.ThrowsException(typeof(DeviceCommandException), () => bus.Open(id));
        }

        private static void AssertFails(UartDeviceBus bus, ErrorCode code)
        {
            AssertFails(bus, Bedroom, code);
        }

        private static void AssertFails(UartDeviceBus bus, DeviceId id, ErrorCode code)
        {
            try
            {
                bus.Open(id);
            }
            catch (DeviceCommandException error)
            {
                Assert.AreEqual((int)code, (int)error.Code);
                return;
            }

            Assert.IsTrue(false, "L'ordre aurait dû échouer.");
        }

        private static void WaitUntil(Condition condition, string expected)
        {
            for (int i = 0; i < 300; i++)
            {
                if (condition())
                {
                    return;
                }

                Thread.Sleep(10);
            }

            Assert.IsTrue(false, "Jamais arrivé : " + expected);
        }

        private delegate bool Condition();
    }
}
