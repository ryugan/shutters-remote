using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>The groups of the network and several requests at once, against the fake module.</summary>
    [TestClass]
    public class ZigbeeGroupsTests
    {
        private static readonly DeviceId Bedroom = new(0x00124B0000000001);
        private static readonly DeviceId Office = new(0x00124B0000000002);
        private static readonly DeviceId Kitchen = new(0x00124B0000000003);

        /// <summary>
        /// The number depends on who is in the group, not on the order of the list. Removing a device gives another
        /// number: the removed one, which still has the old number, stays still.
        /// </summary>
        [TestMethod]
        public void Number_FollowsTheMembers()
        {
            int number = ZigbeeGroup.ComputeNumber([Bedroom, Office, Kitchen]);

            Assert.AreEqual(number, ZigbeeGroup.ComputeNumber([Kitchen, Bedroom, Office]));
            Assert.AreNotEqual(number, ZigbeeGroup.ComputeNumber([Bedroom, Office]));
            Assert.AreNotEqual(number, ZigbeeGroup.ComputeNumber([Bedroom, Office, new DeviceId(0x00124B0000000004)]));
            Assert.IsTrue(number >= 0x4000 && number <= 0x7FFF);
        }

        /// <summary>
        /// All the devices make a group, then each group of the file. A group of the file that names the whole house,
        /// or a single device, adds nothing.
        /// </summary>
        [TestMethod]
        public void Groups_AreMergedWhenTheyHaveTheSameMembers()
        {
            Device[] devices = CreateDevices().GetAll();
            RecordingStatusDisplay display = new();
            ZigbeeGroups groups = new(
                devices,
                [
                    new DeviceGroup("Upstairs", [devices[0], devices[1]]),
                    new DeviceGroup("House", [devices[2], devices[0], devices[1]]),
                    new DeviceGroup("Alone", [devices[2]]),
                ],
                display);

            Assert.AreEqual(2, groups.GetAll().Length);
            Assert.AreEqual(3, groups.GetAll()[0].Members.Length);
            Assert.AreEqual(2, groups.GetAll()[1].Members.Length);
            Assert.AreEqual(0, display.Count, display.AllMessages);
        }

        /// <summary>
        /// Two different groups get the same number, which these addresses were chosen for. The second one is left out,
        /// or it would move the devices of the first one. The trace names it: otherwise nobody knows why its devices
        /// obey one by one.
        /// </summary>
        [TestMethod]
        public void GroupWithATakenNumber_IsLeftOutAndNamed()
        {
            Shutter bedroom = new(Bedroom, "Bedroom");
            Shutter office = new(Office, "Office");
            Shutter kitchen = new(Kitchen, "Kitchen");
            Shutter attic = new(new DeviceId(0x00124B00000028F8), "Attic");
            RecordingStatusDisplay display = new();

            ZigbeeGroups groups = new(
                [bedroom, office, kitchen, attic],
                [new DeviceGroup("Upstairs", [bedroom, office]), new DeviceGroup("Downstairs", [kitchen, attic])],
                display);

            Assert.AreEqual(2, groups.GetAll().Length);
            Assert.IsNull(groups.Find([kitchen.Id, attic.Id]));
            Assert.AreEqual(1, display.Count);
            Assert.AreEqual("3 ZigbeeGroups", display.LastLevelAndSource);
            Assert.Contains("« Downstairs »", display.LastMessage);
        }

        /// <summary>
        /// The module refuses a message for a group. The trace says it even when the caller has another way to reach
        /// the devices, as for a stop.
        /// </summary>
        [TestMethod]
        public void RefusedGroupMessage_IsTraced()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = StartWithGroups(module, display))
            {
                DeviceId[] everyone = [Bedroom, Office, Kitchen];
                WaitUntil(() => IsReady(bus, everyone));
                module.Error = "REFUSED 89";

                Assert.ThrowsException(
                    typeof(DeviceCommandException),
                    () => bus.SendToGroup(bus.FindGroup(everyone), DeviceOrderType.Stop, null));
                Assert.Contains("GSTOP", display.AllMessages);
            }
        }

        /// <summary>
        /// After the first readings, each device joins the group. Then one message closes the three of them, with the
        /// words of the protocol.
        /// </summary>
        [TestMethod]
        public void Members_JoinThenObeyOneMessage()
        {
            FakeZigbeeModule module = new();
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = StartWithGroups(module, display))
            {
                DeviceId[] everyone = [Bedroom, Office, Kitchen];
                WaitUntil(() => IsReady(bus, everyone));
                int group = bus.FindGroup(everyone);
                string digits = group.ToString("X4");
                Assert.AreEqual("1 " + digits + ", 2 " + digits + ", 3 " + digits + ", ", module.Memberships);
                Assert.AreEqual(0, bus.FindGroup([Bedroom, Office]));

                bus.SendToGroup(group, DeviceOrderType.Close, null);
                bus.SendToGroup(group, DeviceOrderType.Open, null);
                bus.SendToGroup(group, DeviceOrderType.Stop, null);
                bus.SendToGroup(group, DeviceOrderType.GoTo, new Position(33));

                Assert.AreEqual("GCLOSE, GOPEN, GSTOP, GGOTO 33, ", module.GroupOrders);
                Assert.Contains("Groupe Zigbee " + digits + " prêt : 3 appareils.", display.AllMessages);
            }
        }

        /// <summary>
        /// The office refuses to join: the group is not used at all, or the office would stay behind. The trace names
        /// it.
        /// </summary>
        [TestMethod]
        public void RefusedMember_LeavesTheGroupUnused()
        {
            FakeZigbeeModule module = new() { RefusedMember = "2" };
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = StartWithGroups(module, display))
            {
                WaitUntil(() => display.Count == 2);

                Assert.IsFalse(IsReady(bus, [Bedroom, Office, Kitchen]));
                Assert.Contains("non utilisé : l'appareil 0x00124B0000000002 ne l'a pas rejoint", display.LastMessage);
                bus.Close(Bedroom);
                Assert.AreEqual("CLOSE 1, ", module.Orders);
            }
        }

        /// <summary>
        /// The module never answers the requests to join. The box gives the group up: reading every device and asking
        /// again would never end.
        /// </summary>
        [TestMethod]
        public void MemberWithoutAnswer_IsNotAskedForever()
        {
            FakeZigbeeModule module = new() { IgnoresMembers = true };
            RecordingStatusDisplay display = new();

            using (UartDeviceBus bus = StartWithGroups(module, display))
            {
                WaitUntil(() => display.Count == 2);
                Thread.Sleep(500);

                Assert.AreEqual(1, module.MemberCount);
                Assert.AreEqual(3, module.ReadCount);
                Assert.IsFalse(IsReady(bus, [Bedroom, Office, Kitchen]));
            }
        }

        /// <summary>
        /// The module joins a network again. The devices may have lost their groups: they are asked once more,
        /// otherwise one of them could stay behind until the box restarts.
        /// </summary>
        [TestMethod]
        public void NewNetwork_AsksTheMembersAgain()
        {
            FakeZigbeeModule module = new();
            DeviceId[] everyone = [Bedroom, Office, Kitchen];

            using (UartDeviceBus bus = StartWithGroups(module, new RecordingStatusDisplay()))
            {
                WaitUntil(() => IsReady(bus, everyone));

                module.Send("NET " + FakeZigbeeModule.DefaultNetwork);

                WaitUntil(() => module.MemberCount == 6);
                WaitUntil(() => IsReady(bus, everyone));
            }
        }

        /// <summary>A message for a group that the module could not send is an error, with its cause.</summary>
        [TestMethod]
        public void RefusedGroupOrder_IsAnError()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = StartWithGroups(module, new RecordingStatusDisplay()))
            {
                DeviceId[] everyone = [Bedroom, Office, Kitchen];
                WaitUntil(() => IsReady(bus, everyone));
                module.Error = "NONET";

                ErrorCode code = ErrorCode.Unexpected;

                try
                {
                    bus.SendToGroup(bus.FindGroup(everyone), DeviceOrderType.Close, null);
                }
                catch (DeviceCommandException error)
                {
                    code = error.Code;
                }

                Assert.IsTrue(code == ErrorCode.NetworkUnavailable);
            }
        }

        /// <summary>
        /// Three requests leave without waiting for each other. The answers come in another order, and each one goes
        /// to its own request: only the office fails.
        /// </summary>
        [TestMethod]
        public void SeveralRequests_EachGetTheirOwnAnswer()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module, 3))
            {
                module.LostReplies = 3;
                OrderRun[] runs = StartOrders(bus, Bedroom, Office, Kitchen);
                WaitUntil(() => module.OrderCount == 3);

                module.Send("OK " + runs[2].FindNumber(module));
                module.Send("ERR " + runs[1].FindNumber(module) + " UNREACH");
                module.Send("OK " + runs[0].FindNumber(module));

                Assert.AreEqual("ok, " + (int)ErrorCode.DeviceUnreachable + ", ok, ", Join(runs));
                Assert.AreEqual(1, module.HelloCount);
            }
        }

        /// <summary>Two answers lost together: the module is asked once whether it is there, not twice.</summary>
        [TestMethod]
        public void RequestsLostTogether_SayHelloOnce()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module, 3))
            {
                module.LostReplies = 2;
                OrderRun[] runs = StartOrders(bus, Bedroom, Office);
                string lost = (int)ErrorCode.DeviceUnreachable + ", ";

                Assert.AreEqual(lost + lost, Join(runs));
                Assert.AreEqual(2, module.HelloCount);
            }
        }

        /// <summary>The module restarts: all the requests in progress fail at once, without waiting for their delay.</summary>
        [TestMethod]
        public void Boot_EndsEveryRequest()
        {
            FakeZigbeeModule module = new();

            using (UartDeviceBus bus = Start(module, 3, 60000))
            {
                module.LostReplies = 2;
                OrderRun[] runs = StartOrders(bus, Bedroom, Office);
                WaitUntil(() => module.OrderCount == 2);

                module.Send("BOOT");
                string lost = (int)ErrorCode.DeviceUnreachable + ", ";
                Assert.AreEqual(lost + lost, Join(runs));
            }
        }

        private static bool IsReady(UartDeviceBus bus, DeviceId[] ids)
        {
            return bus.IsGroupReady(bus.FindGroup(ids));
        }

        private static OrderRun[] StartOrders(UartDeviceBus bus, params DeviceId[] ids)
        {
            OrderRun[] runs = new OrderRun[ids.Length];

            for (int i = 0; i < runs.Length; i++)
            {
                runs[i] = new OrderRun(bus, ids[i]);
                runs[i].Start();
            }

            return runs;
        }

        private static string Join(OrderRun[] runs)
        {
            string results = "";

            foreach (OrderRun run in runs)
            {
                results += run.Join() + ", ";
            }

            return results;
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

        private static UartDeviceBus Start(FakeZigbeeModule module, int requestsAtOnce, int replyTimeout = 300)
        {
            UartDeviceBus bus = new(
                module,
                CreateDevices(),
                new RecordingStatusDisplay(),
                new RecordingErrorLog(),
                new ZigbeeModuleLinkOptions(replyTimeout, 100, 20),
                requestsAtOnce);
            bool isRead = false;
            bus.DevicesRead += (sender, e) => isRead = true;
            bus.Start();
            WaitUntil(() => isRead);
            return bus;
        }

        private static UartDeviceBus StartWithGroups(FakeZigbeeModule module, RecordingStatusDisplay display)
        {
            InMemoryDeviceRepository devices = CreateDevices();
            UartDeviceBus bus = new(
                module,
                devices,
                display,
                new RecordingErrorLog(),
                new ZigbeeModuleLinkOptions(300, 100, 20),
                1,
                new ZigbeeGroups(devices.GetAll(), [], display));
            bus.Start();
            return bus;
        }

        private static void WaitUntil(Condition condition)
        {
            for (int i = 0; i < 300; i++)
            {
                if (condition())
                {
                    return;
                }

                Thread.Sleep(10);
            }

            Assert.IsTrue(false, "Jamais arrivé.");
        }

        private delegate bool Condition();

        /// <summary>One order on its own thread, and what became of it.</summary>
        private sealed class OrderRun
        {
            private readonly UartDeviceBus _bus;
            private readonly DeviceId _id;
            private readonly Thread _thread;
            private string _result = "";

            public OrderRun(UartDeviceBus bus, DeviceId id)
            {
                _bus = bus;
                _id = id;
                _thread = new Thread(Run);
            }

            public void Start()
            {
                _thread.Start();
            }

            /// <summary>The number that the box gave to this order, whichever thread went first.</summary>
            public string FindNumber(FakeZigbeeModule module)
            {
                return module.GetOrderNumber(_id.Digits);
            }

            public string Join()
            {
                return _thread.Join(5000) ? _result : "bloqué";
            }

            private void Run()
            {
                try
                {
                    _bus.Close(_id);
                    _result = "ok";
                }
                catch (DeviceCommandException error)
                {
                    _result = ((int)error.Code).ToString();
                }
            }
        }
    }
}
