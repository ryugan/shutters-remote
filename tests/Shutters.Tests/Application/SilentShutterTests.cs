using System;
using System.Threading;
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
    /// <summary>What happens when an order is accepted and nothing comes after it.</summary>
    [TestClass]
    public class SilentShutterTests
    {
        private static readonly TimeSpan Silence = new(0, 1, 0);

        private static readonly ShutterId Bedroom = new(1);
        private static readonly ShutterId Office = new(2);

        /// <summary>
        /// Too early, nobody is disturbed. Once the time is over, only the shutter without news is asked: the office
        /// has said that it arrived.
        /// </summary>
        [TestMethod]
        public void OnlyTheSilentShutter_IsAskedAfterTheDelay()
        {
            RecordingShutterBus bus = new();
            FakeClock clock = new();
            IShutterService service = CreateService(bus, clock);
            service.CloseAll();
            bus.Signal(Office, At(0, ShutterMovement.Stopped));

            clock.AdvanceSeconds(59);
            Assert.AreEqual(0, service.ReadSilentShutters(Silence).RequestedCount);
            clock.AdvanceSeconds(1);
            Assert.AreEqual(1, service.ReadSilentShutters(Silence).RequestedCount);

            Assert.AreEqual(1, bus.ReadCount);
        }

        /// <summary>
        /// Asked once per order, not at every check: a shutter without power would keep the radio busy. A new order
        /// gives a new question.
        /// </summary>
        [TestMethod]
        public void SilentShutter_IsAskedOncePerOrder()
        {
            RecordingShutterBus bus = new();
            FakeClock clock = new();
            IShutterService service = CreateService(bus, clock);

            service.Close(Bedroom);
            clock.AdvanceSeconds(60);
            service.ReadSilentShutters(Silence);
            clock.AdvanceSeconds(60);
            service.ReadSilentShutters(Silence);
            Assert.AreEqual(1, bus.ReadCount);

            service.Open(Bedroom);
            clock.AdvanceSeconds(60);
            service.ReadSilentShutters(Silence);
            Assert.AreEqual(2, bus.ReadCount);
        }

        /// <summary>The answer says that the shutter stopped too early: it is reported like any blocked shutter.</summary>
        [TestMethod]
        public void AnswerStoppedTooEarly_IsReportedAsBlocked()
        {
            RecordingShutterBus bus = new();
            FakeClock clock = new();
            IShutterService service = CreateService(bus, clock);
            BlockedShutterRecorder recorder = new(service);
            service.Close(Bedroom);
            clock.AdvanceSeconds(60);
            bus.StateSignalledWhileReading = At(40, ShutterMovement.Stopped);

            Assert.IsTrue(service.ReadSilentShutters(Silence).IsComplete);
            Assert.AreEqual("Bedroom 40/0, ", recorder.Alerts);
        }

        /// <summary>
        /// The bedroom does not answer: it is in the failures, not among the blocked ones, and the office is still
        /// asked.
        /// </summary>
        [TestMethod]
        public void NoAnswer_IsAFailureAndTheOthersAreAsked()
        {
            RecordingShutterBus bus = new() { SilentShutter = Bedroom };
            FakeClock clock = new();
            IShutterService service = CreateService(bus, clock);
            BlockedShutterRecorder recorder = new(service);
            service.CloseAll();
            clock.AdvanceSeconds(60);

            GroupCommandResultDto result = service.ReadSilentShutters(Silence);

            Assert.AreEqual(2, bus.ReadCount);
            Assert.AreEqual(1, result.Failures.Length);
            Assert.AreEqual("Bedroom", result.Failures[0].Shutter.Name);
            Assert.IsTrue(result.Failures[0].Code == ErrorCode.ShutterUnreachable);
            Assert.AreEqual("", recorder.Alerts);
        }

        /// <summary>Nothing is expected after a stop, or without any order: nobody is asked.</summary>
        [TestMethod]
        public void NothingExpected_AsksNobody()
        {
            RecordingShutterBus bus = new();
            FakeClock clock = new();
            IShutterService service = CreateService(bus, clock);
            service.Close(Bedroom);
            service.Stop(Bedroom);
            clock.AdvanceSeconds(3600);

            service.ReadSilentShutters(Silence);

            Assert.AreEqual(0, bus.ReadCount);
        }

        /// <summary>
        /// A bug while the message is shown is recorded, and the watch goes on: the next silent shutter is still
        /// explained.
        /// </summary>
        [TestMethod]
        public void BugInTheWatch_IsRecordedAndItGoesOn()
        {
            RecordingShutterBus bus = new() { SilentShutter = Bedroom };
            FakeClock clock = new();
            RecordingErrorLog errors = new();
            RecordingStatusDisplay display = new() { ThrowsOnNextMessage = true };
            IShutterRepository shutters = CreateShutters();
            IShutterService service = new ShutterService(shutters, bus, clock);
            IErrorMessageService messages = new ErrorMessageService(
                new StubSettingsRepository(Language.English),
                shutters,
                new ErrorTexts());

            using (MoveWatch watch = new(service, messages, display, errors, new MoveWatchOptions(Silence, 10)))
            {
                watch.Start();
                service.Close(Bedroom);
                clock.AdvanceSeconds(60);
                WaitUntil(() => errors.Errors.Length > 0);
                Assert.AreEqual("Surveillance des volets silencieux : bogue, ", errors.Errors);

                service.Close(Bedroom);
                clock.AdvanceSeconds(60);
                WaitUntil(() => display.Count > 0);
                Assert.AreEqual("Bedroom is not responding. Check its power, then try again.", display.LastMessage);
            }
        }

        private static ShutterState At(int percent, ShutterMovement movement)
        {
            return ShutterState.At(new Position(percent), movement);
        }

        private static IShutterRepository CreateShutters()
        {
            return new InMemoryShutterRepository([new(Bedroom, "Bedroom"), new(Office, "Office")]);
        }

        private static IShutterService CreateService(IShutterBus bus, IClock clock)
        {
            return new ShutterService(CreateShutters(), bus, clock);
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
