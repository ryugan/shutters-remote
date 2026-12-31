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
        private static readonly Location Paris = new(48.8566, 2.3522);

        /// <summary>
        /// The check looks at an interval, never at "is it 07:30 now?". The start is excluded and the end included: two
        /// checks in a row never find the same departure twice, nor miss it.
        /// </summary>
        [TestMethod]
        public void Departure_BelongsToOneIntervalOnly()
        {
            Schedule schedule = Create("07:30", EveryDay());

            AssertNoDeparture(schedule, "2027-01-15 06:28", "2027-01-15 06:29");
            AssertDeparture("2027-01-15 06:30", schedule, "2027-01-15 06:29", "2027-01-15 06:30");
            AssertNoDeparture(schedule, "2027-01-15 06:30", "2027-01-15 06:31");
            AssertDeparture("2027-01-15 06:30", schedule, "2027-01-15 06:20", "2027-01-15 06:35");
        }

        /// <summary>07:30 stays 07:30 on the wall: one hour earlier in UTC in summer.</summary>
        [TestMethod]
        public void Departure_FollowsTheTimeOfTheHouse()
        {
            AssertDeparture("2027-07-15 05:30", Create("07:30", EveryDay()), "2027-07-15 05:20", "2027-07-15 05:35");
        }

        /// <summary>
        /// The days are those of the house. Just after midnight in Paris on Friday, it is still Thursday in UTC.
        /// The 15th of January 2027 is a Friday.
        /// </summary>
        [TestMethod]
        public void Days_AreThoseOfTheHouse()
        {
            Schedule friday = Create("00:15", Only(DayOfWeek.Friday));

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
            Schedule evening = Create("23:55", EveryDay());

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
            Schedule night = Create("02:30", EveryDay());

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
            Schedule schedule = Create("12:00", EveryDay(), 15);
            Schedule sameAfterRestart = Create("12:00", EveryDay(), 15);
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
                Create("12:00", EveryDay(), 60, "One").TryFindDeparture(day, day.AddHours(20), HouseTimeZone.Utc, out DateTime one);
                Create("12:00", EveryDay(), 60, "Two").TryFindDeparture(day, day.AddHours(20), HouseTimeZone.Utc, out DateTime two);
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
            AssertNext("2027-01-15 06:30", Create("07:30", EveryDay()), "2027-01-15 06:29");
            AssertNext("2027-01-16 06:30", Create("07:30", EveryDay()), "2027-01-15 06:30");
            AssertNext("2027-01-15 06:30", Create("07:30", Only(DayOfWeek.Friday)), "2027-01-15 06:29");
            AssertNext("2027-01-22 06:30", Create("07:30", Only(DayOfWeek.Friday)), "2027-01-15 06:30");
            AssertNext("2027-03-29 05:30", Create("07:30", Only(DayOfWeek.Monday)), "2027-03-26 12:00");
        }

        /// <summary>
        /// Paris, at sunrise or sunset: 08:39 and 17:21 on the clock in January, 05:47 and 21:58 in June. The day
        /// after, the sunset is not the same: nothing is stored.
        /// </summary>
        [TestMethod]
        public void SunSchedule_FollowsTheSeasons()
        {
            Assert.AreEqual("08:39", GetSunTime("2027-01-15", SunEvent.Sunrise));
            Assert.AreEqual("17:21", GetSunTime("2027-01-15", SunEvent.Sunset));
            Assert.AreEqual("05:47", GetSunTime("2027-06-21", SunEvent.Sunrise));
            Assert.AreEqual("21:58", GetSunTime("2027-06-21", SunEvent.Sunset));
            Assert.AreEqual("17:23", GetSunTime("2027-01-16", SunEvent.Sunset));
        }

        /// <summary>A negative offset leaves before the event, not after it: other products got this wrong.</summary>
        [TestMethod]
        public void NegativeOffset_LeavesBefore()
        {
            Assert.AreEqual("17:06", GetSunTime("2027-01-15", SunEvent.Sunset, -15));
            Assert.AreEqual("17:36", GetSunTime("2027-01-15", SunEvent.Sunset, 15));
        }

        /// <summary>
        /// "At sunrise, but not before 07:30; at sunset, but not after 21:00". The time is brought back to the limit,
        /// offset included, and never cancelled.
        /// </summary>
        [TestMethod]
        public void Limits_BringTheTimeBack()
        {
            Assert.AreEqual("07:30", GetSunTime("2027-06-21", SunEvent.Sunrise, 0, "07:30"));
            Assert.AreEqual("08:39", GetSunTime("2027-01-15", SunEvent.Sunrise, 0, "07:30"));
            Assert.AreEqual("21:00", GetSunTime("2027-06-21", SunEvent.Sunset, 0, "00:00", "21:00"));
            Assert.AreEqual("21:00", GetSunTime("2027-06-21", SunEvent.Sunset, -30, "00:00", "21:00"));
            Assert.AreEqual("17:21", GetSunTime("2027-01-15", SunEvent.Sunset, 0, "00:00", "21:00"));
            Assert.AreEqual("23:59", GetSunTime("2027-06-21", SunEvent.Sunset, 240));
        }

        /// <summary>The random shift does not cross the limits either.</summary>
        [TestMethod]
        public void RandomShift_StaysWithinTheLimits()
        {
            ScheduleTime limited = AtSun(SunEvent.Sunrise, Paris, 0, "07:30", "07:35");
            Schedule schedule = new("Test", "Good morning", limited, EveryDay(), new TimeSpan(1, 0, 0), SchedulePresence.Home, true);

            for (int i = 0; i < 30; i++)
            {
                DateTime day = TestTime.At("2027-06-01 00:00").AddDays(i);
                Assert.IsTrue(schedule.TryFindNext(day, HouseTimeZone.Paris, out DateTime departure));
                string time = HouseTimeZone.Paris.ToLocal(departure).ToString("HH:mm");
                Assert.IsTrue(string.Compare(time, "07:30") >= 0 && string.Compare(time, "07:35") <= 0, time);
            }
        }

        /// <summary>Near the pole in June there is no sunset: nothing leaves, and nothing fails.</summary>
        [TestMethod]
        public void NoSunset_MeansNoDeparture()
        {
            ScheduleTime time = AtSun(SunEvent.Sunset, new Location(80, 0));
            Schedule schedule = new("Test", "Good night", time, EveryDay(), TimeSpan.Zero, SchedulePresence.Home, true);

            AssertNoDeparture(schedule, "2027-06-20 12:00", "2027-06-21 12:00");
            Assert.IsFalse(schedule.TryFindNext(TestTime.At("2027-06-21 00:00"), HouseTimeZone.Paris, out _));
        }

        /// <summary>
        /// A house that opens at 07:20, 07:21 then 07:22 does not look occupied. Over a year with 60 minutes at most:
        /// the shift moves by more than 5 minutes on most days, goes both ways, and nearly reaches both ends.
        /// </summary>
        [TestMethod]
        public void RandomShift_DoesNotFollowTheDayBefore()
        {
            Schedule schedule = Create("12:00", EveryDay(), 60);
            DateTime day = TestTime.At("2027-01-01 00:00");
            int previous = 0;
            int close = 0;
            int early = 0;
            int smallest = 0;
            int largest = 0;

            for (int i = 0; i < 365; i++)
            {
                Assert.IsTrue(schedule.TryFindNext(day.AddDays(i), HouseTimeZone.Utc, out DateTime departure));
                int shift = (int)((departure - day.AddDays(i)).Ticks / TimeSpan.TicksPerMinute) - (12 * 60);
                close += shift - previous <= 5 && shift - previous >= -5 ? 1 : 0;
                early += shift < 0 ? 1 : 0;
                smallest = shift < smallest ? shift : smallest;
                largest = shift > largest ? shift : largest;
                previous = shift;
            }

            // By chance alone: 9 % of the days are close, and half of them are early.
            Assert.IsTrue(close < 60, close.ToString());
            Assert.IsTrue(early > 140 && early < 225, early.ToString());
            Assert.IsTrue(smallest <= -55 && largest >= 55, smallest.ToString() + " " + largest.ToString());
        }

        /// <summary>
        /// At 23:50 with a random shift, some departures fall after midnight, on the next day. They are announced like
        /// the others: what is announced is always what leaves.
        /// </summary>
        [TestMethod]
        public void NextDeparture_IsTheOneThatLeaves()
        {
            Schedule schedule = Create("23:50", EveryDay(), 60);
            DateTime start = TestTime.At("2027-01-15 12:00");
            int afterMidnight = 0;

            for (int i = 0; i < 20 * 24; i++)
            {
                DateTime after = start.AddHours(i);

                if (schedule.TryFindDeparture(after, after.AddHours(1), HouseTimeZone.Utc, out DateTime departure))
                {
                    Assert.IsTrue(schedule.TryFindNext(after, HouseTimeZone.Utc, out DateTime next));
                    Assert.AreEqual(departure.Ticks, next.Ticks, after.ToString("yyyy-MM-dd HH:mm"));
                    afterMidnight += after.Hour == 0 ? 1 : 0;
                }
            }

            Assert.IsTrue(afterMidnight > 0);
        }

        /// <summary>Each of the 1440 minutes of the day is reached exactly, without a second or a tick around it.</summary>
        [TestMethod]
        public void EveryMinuteOfTheDay_IsExact()
        {
            DateTime midnight = TestTime.At("2027-01-15 00:00");
            int wrong = 0;

            for (int i = 0; i < 24 * 60; i++)
            {
                ScheduleTime time = ScheduleTime.At(new TimeSpan(0, i, 0));
                Schedule schedule = new("Test", "Good morning", time, EveryDay(), TimeSpan.Zero, SchedulePresence.Home, true);

                if (!schedule.TryFindDeparture(midnight.AddTicks(-1), midnight.AddDays(1).AddTicks(-1), HouseTimeZone.Utc, out DateTime departure)
                    || departure.Ticks != midnight.Ticks + (i * TimeSpan.TicksPerMinute))
                {
                    wrong++;
                }
            }

            Assert.AreEqual(0, wrong);
        }

        /// <summary>
        /// Every day of four years, both time changes and the leap day included: 07:30 in Paris leaves at 07:30 on the
        /// clock, to the tick, and only once a day.
        /// </summary>
        [TestMethod]
        public void EveryDayOfFourYears_IsExact()
        {
            Schedule schedule = Create("07:30", EveryDay());
            DateTime day = TestTime.At("2027-01-01 00:00");
            DateTime after = day;
            int wrong = 0;

            for (int i = 0; i < (4 * 365) + 1; i++)
            {
                if (!schedule.TryFindNext(after, HouseTimeZone.Paris, out after)
                    || HouseTimeZone.Paris.ToLocal(after).Ticks != day.AddDays(i).Ticks + TestTime.OfDay("07:30").Ticks)
                {
                    wrong++;
                }
            }

            Assert.AreEqual(0, wrong);
        }

        /// <summary>
        /// The box checks every 20 seconds or so, never at a round time. Over two days, the sunset leaves once a day:
        /// a rounding between two checks would skip it or repeat it. The limits are also tried one tick apart.
        /// </summary>
        [TestMethod]
        public void ChecksAtOddTimes_FindEachDepartureOnce()
        {
            ScheduleTime time = AtSun(SunEvent.Sunset, Paris);
            Schedule schedule = new("Test", "Good night", time, EveryDay(), TimeSpan.Zero, SchedulePresence.Home, true);
            DateTime last = TestTime.At("2027-01-15 00:00").AddTicks(1234567);
            DateTime end = last.AddDays(2);
            int count = 0;

            while (last < end)
            {
                DateTime now = last.AddTicks((20 * TimeSpan.TicksPerSecond) + 1234567);

                if (schedule.TryFindDeparture(last, now, HouseTimeZone.Paris, out _))
                {
                    count++;
                }

                last = now;
            }

            Assert.AreEqual(2, count);

            DateTime sunset = TestTime.At("2027-01-15 16:21");
            Assert.IsFalse(schedule.TryFindDeparture(sunset.AddHours(-1), sunset.AddTicks(-1), HouseTimeZone.Paris, out _));
            Assert.IsTrue(schedule.TryFindDeparture(sunset.AddTicks(-1), sunset, HouseTimeZone.Paris, out _));
            Assert.IsFalse(schedule.TryFindDeparture(sunset, sunset.AddHours(1), HouseTimeZone.Paris, out _));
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
            Assert.ThrowsException(typeof(ArgumentException), () => Create("00:00", EveryDay(), 0, " "));
            Assert.ThrowsException(typeof(ArgumentException), () => Create("00:00", new bool[7]));
            Assert.ThrowsException(typeof(ArgumentException), () => Create("00:00", new bool[6]));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => ScheduleTime.At(new TimeSpan(-1)));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => ScheduleTime.At(new TimeSpan(24, 0, 0)));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => AtSun(SunEvent.Dusk, Paris, -241));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => AtSun(SunEvent.Dusk, Paris, 0, "01:01", "01:00"));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => AtSun(SunEvent.Dusk, Paris, 0, "00:00", "24:00"));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => Create("00:00", EveryDay(), -1));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => Create("00:00", EveryDay(), 121));
        }

        /// <summary>Time on the clock in Paris, for a day like "2027-01-15".</summary>
        private static string GetSunTime(
            string day,
            SunEvent sunEvent,
            int offset = 0,
            string notBefore = "00:00",
            string notAfter = "23:59")
        {
            ScheduleTime time = AtSun(sunEvent, Paris, offset, notBefore, notAfter);
            Schedule schedule = new("Test", "Good night", time, EveryDay(), TimeSpan.Zero, SchedulePresence.Home, true);
            DateTime midnight = HouseTimeZone.Paris.ToUtc(TestTime.At(day + " 00:00"));

            Assert.IsTrue(schedule.TryFindNext(midnight, HouseTimeZone.Paris, out DateTime departure));
            return HouseTimeZone.Paris.ToLocal(departure).ToString("HH:mm");
        }

        private static string GetPresences(SchedulePresence presence, bool isEnabled)
        {
            Schedule schedule = new("Test", "Good morning", ScheduleTime.At(TimeSpan.Zero), EveryDay(), TimeSpan.Zero, presence, isEnabled);
            return (schedule.AppliesWhen(false) ? "home " : "") + (schedule.AppliesWhen(true) ? "away " : "");
        }

        private static Schedule Create(string time, bool[] days, int randomMinutes = 0, string name = "Test")
        {
            return new Schedule(
                name,
                "Good morning",
                ScheduleTime.At(TestTime.OfDay(time)),
                days,
                new TimeSpan(0, randomMinutes, 0),
                SchedulePresence.Home,
                true);
        }

        private static ScheduleTime AtSun(
            SunEvent sunEvent,
            Location location,
            int offsetMinutes = 0,
            string notBefore = "00:00",
            string notAfter = "23:59")
        {
            return ScheduleTime.AtSun(
                sunEvent,
                location,
                new TimeSpan(0, offsetMinutes, 0),
                TestTime.OfDay(notBefore),
                TestTime.OfDay(notAfter));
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
