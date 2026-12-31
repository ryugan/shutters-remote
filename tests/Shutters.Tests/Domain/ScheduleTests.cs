using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Domain
{
    /// <summary>When a schedule leaves. Nothing here needs a clock: the instants are given.</summary>
    [TestClass]
    public class ScheduleTests
    {
        private const int HalfPastSeven = (7 * 60) + 30;
        private const int HalfPastTwo = (2 * 60) + 30;

        /// <summary>
        /// The check looks at an interval, never at "is it 07:30 now?". The start is excluded and the end included: two
        /// checks in a row never find the same departure twice, nor miss it.
        /// </summary>
        [TestMethod]
        public void Departure_BelongsToOneIntervalOnly()
        {
            Schedule schedule = Create(HalfPastSeven, EveryDay());

            AssertNoDeparture(schedule, "2027-01-15 06:28", "2027-01-15 06:29");
            AssertDeparture("2027-01-15 06:30", schedule, "2027-01-15 06:29", "2027-01-15 06:30");
            AssertNoDeparture(schedule, "2027-01-15 06:30", "2027-01-15 06:31");
            AssertDeparture("2027-01-15 06:30", schedule, "2027-01-15 06:20", "2027-01-15 06:35");
        }

        /// <summary>07:30 stays 07:30 on the wall: one hour earlier in UTC in summer.</summary>
        [TestMethod]
        public void Departure_FollowsTheTimeOfTheHouse()
        {
            AssertDeparture("2027-07-15 05:30", Create(HalfPastSeven, EveryDay()), "2027-07-15 05:20", "2027-07-15 05:35");
        }

        /// <summary>
        /// The days are those of the house. Just after midnight in Paris on Friday, it is still Thursday in UTC.
        /// The 15th of January 2027 is a Friday.
        /// </summary>
        [TestMethod]
        public void Days_AreThoseOfTheHouse()
        {
            Schedule friday = Create(15, Only(DayOfWeek.Friday));

            AssertDeparture("2027-01-14 23:15", friday, "2027-01-14 23:10", "2027-01-14 23:20");
            AssertNoDeparture(friday, "2027-01-13 23:10", "2027-01-13 23:20");
            AssertNoDeparture(friday, "2027-01-15 23:10", "2027-01-15 23:20");
        }

        /// <summary>
        /// A late check that runs after midnight still finds the departure of the evening before, at the turn of the
        /// year and after a 29th of February.
        /// </summary>
        [TestMethod]
        public void IntervalOverMidnight_FindsTheEveningBefore()
        {
            Schedule evening = Create((23 * 60) + 55, EveryDay());

            AssertDeparture("2027-12-31 22:55", evening, "2027-12-31 22:50", "2027-12-31 23:05");
            AssertDeparture("2028-02-29 22:55", evening, "2028-02-29 22:50", "2028-02-29 23:05");
        }

        /// <summary>
        /// On the day of the spring change, 02:30 does not exist: it leaves once, at 03:00. On the day of the autumn
        /// change it exists twice: it leaves the first time only.
        /// </summary>
        [TestMethod]
        public void TimeChange_LeavesExactlyOnce()
        {
            Schedule night = Create(HalfPastTwo, EveryDay());

            AssertDeparture("2027-03-28 01:00", night, "2027-03-28 00:50", "2027-03-28 01:05");
            AssertNoDeparture(night, "2027-03-28 01:05", "2027-03-28 12:00");
            AssertDeparture("2027-10-31 00:30", night, "2027-10-31 00:20", "2027-10-31 00:35");
            AssertNoDeparture(night, "2027-10-31 00:35", "2027-10-31 12:00");
        }

        /// <summary>
        /// Over 200 days, the random shift stays within its limit, before and after the time, and is not always the
        /// same. Asking again gives the same answer, so a restart changes nothing.
        /// </summary>
        [TestMethod]
        public void RandomShift_StaysInItsLimitAndDoesNotChangeDuringTheDay()
        {
            Schedule schedule = Create(12 * 60, EveryDay(), 15);
            Schedule sameAfterRestart = Create(12 * 60, EveryDay(), 15);
            DateTime midnight = TestTime.At("2027-01-01 00:00");
            int earliest = 0;
            int latest = 0;
            int changes = 0;
            int previous = 0;

            for (int i = 0; i < 200; i++)
            {
                DateTime day = midnight.AddDays(i);
                Assert.IsTrue(schedule.TryFindDeparture(day, day.AddHours(20), HouseTimeZone.Utc, out DateTime departure));
                Assert.IsTrue(sameAfterRestart.TryFindDeparture(day, day.AddHours(20), HouseTimeZone.Utc, out DateTime again));
                Assert.AreEqual(departure.Ticks, again.Ticks);

                int shift = (int)((departure - day).Ticks / TimeSpan.TicksPerMinute) - (12 * 60);
                earliest = shift < earliest ? shift : earliest;
                latest = shift > latest ? shift : latest;
                changes += shift != previous ? 1 : 0;
                previous = shift;
            }

            Assert.AreEqual(-15, earliest);
            Assert.AreEqual(15, latest);
            Assert.IsTrue(changes > 150, changes.ToString());
        }

        /// <summary>Two schedules at the same time do not get the same shift: the house would look like a robot.</summary>
        [TestMethod]
        public void RandomShift_DependsOnTheName()
        {
            int differences = 0;

            for (int i = 0; i < 20; i++)
            {
                DateTime day = TestTime.At("2027-01-01 00:00").AddDays(i);
                Create(12 * 60, EveryDay(), 60, "One").TryFindDeparture(day, day.AddHours(20), HouseTimeZone.Utc, out DateTime one);
                Create(12 * 60, EveryDay(), 60, "Two").TryFindDeparture(day, day.AddHours(20), HouseTimeZone.Utc, out DateTime two);
                differences += one != two ? 1 : 0;
            }

            Assert.IsTrue(differences > 10, differences.ToString());
        }

        /// <summary>
        /// The next departure is later the same day, or the same day of the next week once it is over. The 15th of
        /// January 2027 is a Friday.
        /// </summary>
        [TestMethod]
        public void NextDeparture_IsWithinTheWeek()
        {
            AssertNext("2027-01-15 06:30", Create(HalfPastSeven, EveryDay()), "2027-01-15 06:29");
            AssertNext("2027-01-16 06:30", Create(HalfPastSeven, EveryDay()), "2027-01-15 06:30");
            AssertNext("2027-01-15 06:30", Create(HalfPastSeven, Only(DayOfWeek.Friday)), "2027-01-15 06:29");
            AssertNext("2027-01-22 06:30", Create(HalfPastSeven, Only(DayOfWeek.Friday)), "2027-01-15 06:30");
            AssertNext("2027-03-29 05:30", Create(HalfPastSeven, Only(DayOfWeek.Monday)), "2027-03-26 12:00");
        }

        /// <summary>Home, away or always, and never when it is disabled.</summary>
        [TestMethod]
        public void AppliesWhen_DependsOnThePresence()
        {
            Assert.AreEqual("home ", GetPresences(SchedulePresence.Home, true));
            Assert.AreEqual("away ", GetPresences(SchedulePresence.Away, true));
            Assert.AreEqual("home away ", GetPresences(SchedulePresence.Always, true));
            Assert.AreEqual("", GetPresences(SchedulePresence.Always, false));
        }

        /// <summary>A schedule that makes no sense cannot exist, whatever the file says.</summary>
        [TestMethod]
        public void InvalidSchedule_IsRefused()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => Create(0, EveryDay(), 0, " "));
            Assert.ThrowsException(typeof(ArgumentException), () => Create(0, new bool[7]));
            Assert.ThrowsException(typeof(ArgumentException), () => Create(0, new bool[6]));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => Create(-1, EveryDay()));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => Create(24 * 60, EveryDay()));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => Create(0, EveryDay(), -1));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => Create(0, EveryDay(), Schedule.MaxRandomMinutes + 1));
        }

        private static string GetPresences(SchedulePresence presence, bool isEnabled)
        {
            Schedule schedule = new("Test", "Good morning", 0, EveryDay(), 0, presence, isEnabled);
            return (schedule.AppliesWhen(false) ? "home " : "") + (schedule.AppliesWhen(true) ? "away " : "");
        }

        private static Schedule Create(int minuteOfDay, bool[] days, int randomMinutes = 0, string name = "Test")
        {
            return new Schedule(name, "Good morning", minuteOfDay, days, randomMinutes, SchedulePresence.Home, true);
        }

        private static bool[] EveryDay()
        {
            return [true, true, true, true, true, true, true];
        }

        private static bool[] Only(DayOfWeek day)
        {
            bool[] days = new bool[7];
            days[(int)day] = true;
            return days;
        }

        private static void AssertDeparture(string expected, Schedule schedule, string after, string until)
        {
            Assert.IsTrue(
                schedule.TryFindDeparture(TestTime.At(after), TestTime.At(until), HouseTimeZone.Paris, out DateTime departure),
                after);
            Assert.AreEqual(TestTime.At(expected).Ticks, departure.Ticks, after);
        }

        private static void AssertNext(string expected, Schedule schedule, string after)
        {
            Assert.IsTrue(schedule.TryFindNext(TestTime.At(after), HouseTimeZone.Paris, out DateTime departure), after);
            Assert.AreEqual(TestTime.At(expected).Ticks, departure.Ticks, after);
        }

        private static void AssertNoDeparture(Schedule schedule, string after, string until)
        {
            Assert.IsFalse(
                schedule.TryFindDeparture(TestTime.At(after), TestTime.At(until), HouseTimeZone.Paris, out _),
                after);
        }
    }
}
