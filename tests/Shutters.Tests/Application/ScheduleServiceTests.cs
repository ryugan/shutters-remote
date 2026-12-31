using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    /// <summary>What leaves between two checks, and the thread that runs it. Paris time, in January: 07:30 is 06:30 UTC.</summary>
    [TestClass]
    public class ScheduleServiceTests
    {
        /// <summary>Checked every 20 seconds, the schedule leaves once, then again the next day.</summary>
        [TestMethod]
        public void Departure_IsGivenOncePerDay()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")]);
            clock.Set("2027-01-15 06:29");
            service.TakeDue();

            Assert.AreEqual("Morning, ", TakeDueDuring(service, clock, 10 * 60));
            clock.Set("2027-01-16 06:29");
            Assert.AreEqual("", TakeDue(service));
            Assert.AreEqual("Morning, ", TakeDueDuring(service, clock, 10 * 60));
        }

        /// <summary>
        /// A device kept busy checks late. Up to 15 minutes the departure is kept; beyond, it is forgotten rather than
        /// done at a surprising time.
        /// </summary>
        [TestMethod]
        public void LateCheck_IsAcceptedForFifteenMinutes()
        {
            Assert.AreEqual("Morning, ", TakeDueBetween("2027-01-15 06:00", "2027-01-15 06:44"));
            Assert.AreEqual("", TakeDueBetween("2027-01-15 06:00", "2027-01-15 06:45"));
            Assert.AreEqual("", TakeDueBetween("2027-01-15 06:00", "2027-01-15 12:00"));
        }

        /// <summary>
        /// The device starts in 1970, then receives the time. Nothing leaves before, nor for the 57 years in between.
        /// The next departure works.
        /// </summary>
        [TestMethod]
        public void TimeReceivedLater_StartsFromThere()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")]);
            clock.Set("1970-01-02 06:29");
            Assert.IsFalse(service.IsTimeKnown);
            Assert.AreEqual("", TakeDueDuring(service, clock, 5 * 60));

            clock.Set("2027-01-15 06:31");
            Assert.IsTrue(service.IsTimeKnown);
            Assert.AreEqual("", TakeDue(service));

            clock.Set("2027-01-16 06:29");
            service.TakeDue();
            Assert.AreEqual("Morning, ", TakeDueDuring(service, clock, 5 * 60));
        }

        /// <summary>The clock is corrected by two minutes just after a departure: it does not leave again.</summary>
        [TestMethod]
        public void ClockSetBackALittle_DoesNotRepeatTheDeparture()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")]);
            clock.Set("2027-01-15 06:29");
            service.TakeDue();
            clock.Set("2027-01-15 06:31");
            Assert.AreEqual("Morning, ", TakeDue(service));

            clock.Set("2027-01-15 06:29");
            Assert.AreEqual("", TakeDueDuring(service, clock, 10 * 60));
        }

        /// <summary>A clock that was a year ahead comes back: the schedules do not stay silent for a year.</summary>
        [TestMethod]
        public void ClockSetBackALot_StartsAgain()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")]);
            clock.Set("2028-01-15 12:00");
            service.TakeDue();

            clock.Set("2027-01-15 06:29");
            Assert.AreEqual("Morning, ", TakeDueDuring(service, clock, 5 * 60));
        }

        /// <summary>
        /// The oldest departure comes first, whatever the file says, so that the last order is the right one. At the
        /// same minute, the order of the file decides. A disabled schedule never leaves.
        /// </summary>
        [TestMethod]
        public void SeveralDepartures_ComeInOrder()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(
                clock,
                [
                    Create("Third", "07:35"),
                    Create("First", "07:31"),
                    Create("Off", "07:31", false),
                    Create("Second", "07:31"),
                ]);
            clock.Set("2027-01-15 06:30");
            service.TakeDue();
            clock.Set("2027-01-15 06:36");

            Assert.AreEqual("First, Second, Third, ", TakeDue(service));
        }

        /// <summary>While suspended nothing leaves, and starting again does not run what was due in between.</summary>
        [TestMethod]
        public void Suspended_LosesWhatWasDue()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30"), Create("Later", "07:40")]);
            clock.Set("2027-01-15 06:29");
            service.TakeDue();

            service.SetSuspended(true);
            Assert.AreEqual("", TakeDueDuring(service, clock, 5 * 60));
            service.SetSuspended(false);
            Assert.AreEqual("Later, ", TakeDueDuring(service, clock, 10 * 60));
        }

        /// <summary>
        /// Leaving the house swaps the schedules: those of the presence stop, those of the absence start, and the
        /// others go on.
        /// </summary>
        [TestMethod]
        public void Away_SwapsTheSchedules()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(
                clock,
                [
                    Create("Home", "07:30"),
                    Create("Away", "07:30", true, SchedulePresence.Away),
                    Create("Always", "07:30", true, SchedulePresence.Always),
                ]);
            clock.Set("2027-01-15 06:29");
            service.TakeDue();
            Assert.AreEqual("Home, Always, ", TakeDueDuring(service, clock, 5 * 60));

            service.SetAway(true);
            clock.Set("2027-01-16 06:29");
            service.TakeDue();
            Assert.AreEqual("Away, Always, ", TakeDueDuring(service, clock, 5 * 60));
        }

        /// <summary>
        /// The power is cut before 07:30. Back within 15 minutes the schedule leaves, even when the time is only
        /// received after the start. Back later, it is forgotten.
        /// </summary>
        [TestMethod]
        public void PowerCutDuringTheDeparture_IsCaughtUpForFifteenMinutes()
        {
            Assert.AreEqual("Morning, ", TakeDueAfterACut("2027-01-15 06:20", "2027-01-15 06:40"));
            Assert.AreEqual("", TakeDueAfterACut("2027-01-15 06:20", "2027-01-15 06:50"));
            Assert.AreEqual("Morning, ", TakeDueAfterACut("2027-01-10 12:00", "2027-01-15 06:40"));
        }

        /// <summary>
        /// The power is cut just after the departure: the schedule does not leave a second time. The state was saved
        /// before the orders left.
        /// </summary>
        [TestMethod]
        public void PowerCutAfterTheDeparture_DoesNotRepeatIt()
        {
            FakeClock clock = new();
            RecordingScheduleStateRepository states = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")], states);
            clock.Set("2027-01-15 06:29");
            service.TakeDue();
            clock.Set("2027-01-15 06:30");
            Assert.AreEqual("Morning, ", TakeDue(service));

            clock.Set("2027-01-15 06:35");
            Assert.AreEqual("", TakeDue(CreateService(clock, [Create("Morning", "07:30")], states)));
        }

        /// <summary>
        /// A new box switched on at 07:40 does not run the schedule of 07:30: nobody asked for it.
        /// </summary>
        [TestMethod]
        public void VeryFirstStart_CatchesNothingUp()
        {
            FakeClock clock = new();
            clock.Set("2027-01-15 06:40");

            Assert.AreEqual("", TakeDue(CreateService(clock, [Create("Morning", "07:30")])));
        }

        /// <summary>Suspended and away are found again after a restart.</summary>
        [TestMethod]
        public void SuspendedAndAway_SurviveARestart()
        {
            RecordingScheduleStateRepository states = new();
            IScheduleService service = CreateService(new FakeClock(), [], states);
            Assert.IsFalse(service.IsSuspended);
            Assert.IsFalse(service.IsAway);

            service.SetSuspended(true);
            service.SetAway(true);

            IScheduleService restarted = CreateService(new FakeClock(), [], states);
            Assert.IsTrue(restarted.IsSuspended);
            Assert.IsTrue(restarted.IsAway);
        }

        /// <summary>
        /// A day of checks every 20 seconds writes twice: at the first check and at the departure. The memory of the
        /// device wears out.
        /// </summary>
        [TestMethod]
        public void State_IsSavedOnlyWhenItMatters()
        {
            FakeClock clock = new();
            RecordingScheduleStateRepository states = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")], states);
            clock.Set("2027-01-15 05:00");

            TakeDueDuring(service, clock, 24 * 60 * 60);

            Assert.AreEqual(2, states.SaveCount);
        }

        /// <summary>
        /// The box checks every 20 seconds. As long as nothing can leave, it does not compute the sun again: once after
        /// the first check, then around the departure.
        /// </summary>
        [TestMethod]
        public void QuietHours_AreNotComputedAgain()
        {
            FakeClock clock = new();
            StubScheduleRepository schedules = new([Create("Morning", "07:30")]);
            IScheduleService service = CreateService(clock, schedules);
            clock.Set("2027-01-15 04:00");
            service.TakeDue();
            clock.Set("2027-01-15 04:01");
            service.TakeDue();
            int readCount = schedules.ReadCount;

            Assert.AreEqual("", TakeDueDuring(service, clock, 60 * 60));
            Assert.AreEqual(readCount, schedules.ReadCount);

            clock.Set("2027-01-15 06:30");
            Assert.AreEqual("Morning, ", TakeDue(service));
        }

        /// <summary>
        /// The clock was a week ahead, then is corrected. The quiet hours computed with the wrong time are forgotten,
        /// and the schedule of the day leaves.
        /// </summary>
        [TestMethod]
        public void QuietHours_AreForgottenWhenTheClockGoesBack()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")]);
            clock.Set("2027-01-22 05:00");
            service.TakeDue();
            clock.Set("2027-01-22 05:01");
            service.TakeDue();

            clock.Set("2027-01-15 06:29");
            service.TakeDue();
            Assert.AreEqual("Morning, ", TakeDueDuring(service, clock, 5 * 60));
        }

        /// <summary>
        /// The house becomes empty during the quiet hours: the schedule of the empty house still leaves, since the
        /// quiet hours do not depend on the mode.
        /// </summary>
        [TestMethod]
        public void QuietHours_DoNotHideAChangeOfMode()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Away", "07:30", true, SchedulePresence.Away)]);
            clock.Set("2027-01-15 05:00");
            service.TakeDue();
            clock.Set("2027-01-15 05:01");
            service.TakeDue();

            service.SetAway(true);
            clock.Set("2027-01-15 06:30");
            Assert.AreEqual("Away, ", TakeDue(service));
        }

        /// <summary>
        /// The earliest schedule that applies is announced, in the time of the house. Nothing is announced while
        /// suspended, without the time, or without any schedule.
        /// </summary>
        [TestMethod]
        public void FindNext_GivesTheEarliestThatApplies()
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(
                clock,
                [Create("Evening", "21:00"), Create("Morning", "07:30"), Create("Away", "06:00", true, SchedulePresence.Away)]);
            clock.Set("2027-01-15 04:00");
            Assert.AreEqual("Morning", service.FindNext()!.ScheduleName);
            Assert.AreEqual(TestTime.At("2027-01-15 07:30").Ticks, service.FindNext()!.LocalTime.Ticks);

            service.SetAway(true);
            Assert.AreEqual("Away", service.FindNext()!.ScheduleName);
            service.SetSuspended(true);
            Assert.IsNull(service.FindNext());

            service.SetSuspended(false);
            clock.Set("1970-01-01 00:00");
            Assert.IsNull(service.FindNext());
            clock.Set("2027-01-15 04:00");
            Assert.IsNull(CreateService(clock, []).FindNext());
        }

        /// <summary>
        /// The console announces the next departure at the start, after each departure and when the schedules are
        /// suspended, not at every check.
        /// </summary>
        [TestMethod]
        public void NextDeparture_IsAnnouncedWhenItChanges()
        {
            FakeClock clock = new();
            RecordingStatusDisplay display = new();
            clock.Set("2027-01-15 06:29");
            IScheduleService service = CreateService(clock, [Create("Good", "07:30")]);

            using (ScheduleWatch watch = CreateWatch(service, new RecordingScenarioService(), display, new RecordingErrorLog()))
            {
                watch.Start();
                Thread.Sleep(100);
                clock.Set("2027-01-15 06:30");
                WaitUntil(() => display.Count == 3);
                service.SetSuspended(true);
                WaitUntil(() => display.Count == 4);
                Thread.Sleep(100);
            }

            Assert.AreEqual(
                "Prochaine programmation : « Good », le 15/01/2027 à 07:30.\n"
                + "Programmation « Good » : « Run Good ».\n"
                + "Prochaine programmation : « Good », le 16/01/2027 à 07:30.\n"
                + "Programmations suspendues.\n",
                display.AllMessages);
        }

        /// <summary>
        /// The first scenario has a bug: it is recorded, the one that leaves at the same time still runs, and so does
        /// the one of the next day.
        /// </summary>
        [TestMethod]
        public void BugInAScenario_DoesNotStopTheOthers()
        {
            FakeClock clock = new();
            RecordingScenarioService scenarios = new() { BrokenScenario = "Run Broken" };
            RecordingErrorLog errors = new();
            clock.Set("2027-01-15 06:29");

            using (ScheduleWatch watch = CreateWatch(
                CreateService(clock, [Create("Broken", "07:30"), Create("Good", "07:30")]),
                scenarios,
                new RecordingStatusDisplay(),
                errors))
            {
                watch.Start();
                Thread.Sleep(100);
                clock.Set("2027-01-15 06:30");
                WaitUntil(() => scenarios.Names == "Run Broken, Run Good, ");
                Assert.AreEqual("ScheduleWatch : bogue, ", errors.Errors);

                clock.Set("2027-01-16 06:29");
                Thread.Sleep(100);
                clock.Set("2027-01-16 06:30");
                WaitUntil(() => scenarios.Names == "Run Broken, Run Good, Run Broken, Run Good, ");
            }
        }

        /// <summary>Without the time, the console says once why nothing leaves, not at every check.</summary>
        [TestMethod]
        public void UnknownTime_IsSaidOnce()
        {
            FakeClock clock = new();
            RecordingStatusDisplay display = new();
            clock.Set("1970-01-01 00:00");

            using (ScheduleWatch watch = CreateWatch(CreateService(clock, []), new RecordingScenarioService(), display, new RecordingErrorLog()))
            {
                watch.Start();
                WaitUntil(() => display.Count > 0);
                Thread.Sleep(100);
            }

            Assert.AreEqual("Heure inconnue : aucune programmation ne partira avant de la recevoir.\n", display.AllMessages);
        }

        private static string TakeDueBetween(string firstCheck, string secondCheck)
        {
            FakeClock clock = new();
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")]);
            clock.Set(firstCheck);
            service.TakeDue();
            clock.Set(secondCheck);

            return TakeDue(service);
        }

        /// <summary>Checks once before the cut, then restarts without the time, and receives it.</summary>
        private static string TakeDueAfterACut(string lastCheck, string back)
        {
            FakeClock clock = new();
            RecordingScheduleStateRepository states = new();
            clock.Set(lastCheck);
            CreateService(clock, [Create("Morning", "07:30")], states).TakeDue();

            clock.Set("1970-01-01 00:00");
            IScheduleService service = CreateService(clock, [Create("Morning", "07:30")], states);
            Assert.AreEqual("", TakeDue(service));
            clock.Set(back);

            return TakeDue(service);
        }

        private static string TakeDueDuring(IScheduleService service, FakeClock clock, int seconds)
        {
            string names = "";

            for (int i = 0; i < seconds; i += 20)
            {
                clock.AdvanceSeconds(20);
                names += TakeDue(service);
            }

            return names;
        }

        private static string TakeDue(IScheduleService service)
        {
            string names = "";

            foreach (Schedule schedule in service.TakeDue())
            {
                names += schedule.Name + ", ";
            }

            return names;
        }

        private static Schedule Create(
            string name,
            string time,
            bool isEnabled = true,
            SchedulePresence presence = SchedulePresence.Home)
        {
            return new Schedule(name, "Run " + name, ScheduleTime.At(TestTime.OfDay(time)), [true, true, true, true, true, true, true], TimeSpan.Zero, presence, isEnabled);
        }

        private static IScheduleService CreateService(IClock clock, Schedule[] schedules, IScheduleStateRepository? states = null)
        {
            return CreateService(clock, new StubScheduleRepository(schedules), states);
        }

        private static IScheduleService CreateService(IClock clock, IScheduleRepository schedules, IScheduleStateRepository? states = null)
        {
            return new ScheduleService(
                schedules,
                new StubSettingsRepository(Language.English),
                states ?? new RecordingScheduleStateRepository(),
                clock);
        }

        private static ScheduleWatch CreateWatch(
            IScheduleService schedules,
            IScenarioService scenarios,
            IStatusDisplay display,
            IErrorLog errors)
        {
            return new ScheduleWatch(
                schedules,
                scenarios,
                new ErrorMessageService(
                    new StubSettingsRepository(Language.English),
                    new InMemoryDeviceRepository([]),
                    new ErrorTexts()),
                display,
                errors,
                new ScheduleWatchOptions(10));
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
