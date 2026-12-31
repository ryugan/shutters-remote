using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    /// <summary>Which orders the service follows, and when it forgets them. The rule itself is in ShutterMoveTests.</summary>
    [TestClass]
    public class BlockedShutterTests
    {
        private static readonly ShutterId Bedroom = new(1);
        private static readonly ShutterId Office = new(2);

        /// <summary>
        /// Something holds the bedroom at 40 % while everything closes: one alert, for this shutter only, and not
        /// again when the module repeats the state.
        /// </summary>
        [TestMethod]
        public void StoppedBeforeTheEnd_IsReportedOnce()
        {
            RecordingShutterBus bus = new();
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);
            Signal(bus, Bedroom, 100, ShutterMovement.Stopped);
            Signal(bus, Office, 100, ShutterMovement.Stopped);

            service.CloseAll();
            Signal(bus, Bedroom, 60, ShutterMovement.Closing);
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);
            Signal(bus, Office, 0, ShutterMovement.Stopped);
            Assert.AreEqual("Bedroom 40/0, ", recorder.Alerts);

            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);
            Assert.AreEqual("Bedroom 40/0, ", recorder.Alerts);
        }

        /// <summary>
        /// The two forms are told apart: the bedroom never left, the office was stopped on its way by an obstacle.
        /// </summary>
        [TestMethod]
        public void NeverMoved_IsNotReportedLikeAnObstacle()
        {
            RecordingShutterBus bus = new();
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);
            Signal(bus, Bedroom, 100, ShutterMovement.Stopped);
            Signal(bus, Office, 100, ShutterMovement.Stopped);

            service.CloseAll();
            Signal(bus, Bedroom, 100, ShutterMovement.Stopped);
            Signal(bus, Office, 15, ShutterMovement.Stopped);

            Assert.AreEqual("Bedroom 100/0 never moved, Office 15/0, ", recorder.Alerts);
        }

        /// <summary>
        /// Every way of asking for a move is followed: open, go to, favorite, raise and lower, with the target the
        /// person asked for.
        /// </summary>
        [TestMethod]
        public void EveryKindOfMove_IsFollowed()
        {
            Assert.AreEqual("Bedroom 50/100, ", BlockAt50(0, service => service.Open(Bedroom)));
            Assert.AreEqual("Bedroom 50/0, ", BlockAt50(100, service => service.Close(Bedroom)));
            Assert.AreEqual("Bedroom 50/20, ", BlockAt50(100, service => service.GoTo(Bedroom, new Position(20))));
            Assert.AreEqual("Bedroom 50/30, ", BlockAt50(100, service => service.GoToFavorite(Bedroom)));
            Assert.AreEqual("Bedroom 50/80, ", BlockAt50(10, service => service.Raise(Bedroom, new MoveStep(70))));
            Assert.AreEqual("Bedroom 50/20, ", BlockAt50(90, service => service.Lower(Bedroom, new MoveStep(70))));
        }

        /// <summary>The person stopped the shutter from the application: it is where they wanted it.</summary>
        [TestMethod]
        public void StopOrder_IsNotAnAlert()
        {
            RecordingShutterBus bus = new();
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);

            service.CloseAll();
            service.StopAll();
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);

            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>
        /// A second order replaces the first: only the last target counts, whether the shutter reaches it or not.
        /// </summary>
        [TestMethod]
        public void NewOrder_ReplacesThePreviousTarget()
        {
            RecordingShutterBus bus = new();
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);

            service.Close(Bedroom);
            service.GoTo(Bedroom, new Position(40));
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);
            Assert.AreEqual("", recorder.Alerts);

            service.Close(Bedroom);
            service.Open(Bedroom);
            Signal(bus, Bedroom, 70, ShutterMovement.Stopped);
            Assert.AreEqual("Bedroom 70/100, ", recorder.Alerts);
        }

        /// <summary>
        /// Two people at once, on the button and through Alexa: the answer to the first order is slow, and the second
        /// is sent meanwhile. The shutter obeys the last one, so reaching its target is not an alert.
        /// </summary>
        [TestMethod]
        public void TwoOrdersAtOnce_FollowTheLastOneSent()
        {
            RecordingShutterBus bus = new() { NextAnswerDelay = 100 };
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);
            Thread first = new(() => service.Close(Bedroom));

            first.Start();
            Thread.Sleep(30);
            Assert.AreEqual("Close 1", bus.LastOrder);
            service.Open(Bedroom);
            first.Join();
            Signal(bus, Bedroom, 100, ShutterMovement.Stopped);

            Assert.AreEqual("Open 1", bus.LastOrder);
            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>
        /// The wall remote sends the shutter back up, then stops it: nobody has to be warned, even if the shutter
        /// ends below its starting point.
        /// </summary>
        [TestMethod]
        public void WallRemoteInTheOtherDirection_IsNotAnAlert()
        {
            RecordingShutterBus bus = new();
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);
            Signal(bus, Bedroom, 100, ShutterMovement.Stopped);

            service.Close(Bedroom);
            Signal(bus, Bedroom, 40, ShutterMovement.Closing);
            Signal(bus, Bedroom, 50, ShutterMovement.Opening);
            Signal(bus, Bedroom, 70, ShutterMovement.Stopped);

            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>
        /// The order failed, and the person was told so at once. It does not give a second alert, and neither does
        /// the previous order, since the failed one may have been carried out.
        /// </summary>
        [TestMethod]
        public void FailedOrder_IsNotFollowed()
        {
            RecordingShutterBus bus = new();
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);
            service.Close(Bedroom);
            bus.IsFailing = true;
            bus.FailureCode = ErrorCode.ShutterUnreachable;

            Assert.ThrowsException(typeof(ShutterCommandException), () => service.Open(Bedroom));
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);

            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>
        /// The box loses the shutter just after the order and finds it an hour later: someone moved it since, and the
        /// old order must not wake up.
        /// </summary>
        [TestMethod]
        public void ShutterFoundAgainMuchLater_IsNotAnAlert()
        {
            RecordingShutterBus bus = new();
            FakeClock clock = new();
            IShutterService service = CreateService(bus, clock);
            BlockedShutterRecorder recorder = new(service);

            service.Close(Bedroom);
            clock.AdvanceSeconds(3600);
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);

            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>A shutter moved by the wall remote alone, without any order from here, is never reported.</summary>
        [TestMethod]
        public void MoveWithoutAnyOrder_IsNotAnAlert()
        {
            RecordingShutterBus bus = new();
            BlockedShutterRecorder recorder = new(CreateService(bus, new FakeClock()));

            Signal(bus, Bedroom, 60, ShutterMovement.Closing);
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);

            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>
        /// The positions said are real openings: this motor at 33 is really half open.
        /// </summary>
        [TestMethod]
        public void Positions_AreRealOpenings()
        {
            RecordingShutterBus bus = new();
            Shutter shutter = new(Bedroom, "Bedroom", "", null, new Calibration([new(new Position(50), new Position(33))]));
            IShutterService service = new ShutterService(new InMemoryShutterRepository([shutter]), bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);

            service.Close(Bedroom);
            Signal(bus, Bedroom, 33, ShutterMovement.Stopped);

            Assert.AreEqual("Bedroom 50/0, ", recorder.Alerts);
        }

        /// <summary>
        /// The device receives the time while a shutter moves: its clock jumps by 57 years. The move is still
        /// followed, and the obstacle is reported.
        /// </summary>
        [TestMethod]
        public void TimeReceivedDuringTheMove_DoesNotHideTheObstacle()
        {
            RecordingShutterBus bus = new();
            FakeClock clock = new();
            clock.Set("1970-01-01 00:01");
            IShutterService service = CreateService(bus, clock);
            BlockedShutterRecorder recorder = new(service);
            Signal(bus, Bedroom, 100, ShutterMovement.Stopped);

            service.Close(Bedroom);
            clock.Set("2027-01-15 06:30");
            Signal(bus, Bedroom, 40, ShutterMovement.Stopped);

            Assert.AreEqual("Bedroom 40/0, ", recorder.Alerts);
        }

        private static string BlockAt50(int start, ServiceOrder order)
        {
            RecordingShutterBus bus = new() { State = ShutterState.At(new Position(start), ShutterMovement.Stopped) };
            IShutterService service = CreateService(bus, new FakeClock());
            BlockedShutterRecorder recorder = new(service);

            order(service);
            Signal(bus, Bedroom, 50, ShutterMovement.Stopped);

            return recorder.Alerts;
        }

        private static void Signal(RecordingShutterBus bus, ShutterId id, int percent, ShutterMovement movement)
        {
            bus.Signal(id, ShutterState.At(new Position(percent), movement));
        }

        private static IShutterService CreateService(IShutterBus bus, IClock clock)
        {
            Shutter[] shutters =
            [
                new(Bedroom, "Bedroom", "", new Position(30)),
                new(Office, "Office"),
            ];

            return new ShutterService(new InMemoryShutterRepository(shutters), bus, clock);
        }

        private delegate void ServiceOrder(IShutterService service);
    }
}
