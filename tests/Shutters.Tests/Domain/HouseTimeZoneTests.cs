using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Domain
{
    /// <summary>The device only knows UTC. These tests fix the time on the wall of the house.</summary>
    [TestClass]
    public class HouseTimeZoneTests
    {
        /// <summary>Paris is one hour ahead in winter and two in summer. Local midnight can be the day before in UTC.</summary>
        [TestMethod]
        public void Paris_IsOneHourAheadInWinterAndTwoInSummer()
        {
            AssertBothWays(HouseTimeZone.Paris, "2027-01-15 07:30", "2027-01-15 06:30");
            AssertBothWays(HouseTimeZone.Paris, "2027-07-15 07:30", "2027-07-15 05:30");
            AssertBothWays(HouseTimeZone.Paris, "2027-01-01 00:15", "2026-12-31 23:15");
        }

        /// <summary>
        /// The change happens at 01:00 UTC on the last Sunday of March and October, whatever the date: the 28th and
        /// the 31st in 2027, the 26th and the 29th in 2028.
        /// </summary>
        [TestMethod]
        public void Change_HappensOnTheLastSunday()
        {
            AssertLocal("2027-03-28 00:59", "2027-03-28 01:59");
            AssertLocal("2027-03-28 01:00", "2027-03-28 03:00");
            AssertLocal("2027-10-31 00:59", "2027-10-31 02:59");
            AssertLocal("2027-10-31 01:00", "2027-10-31 02:00");
            AssertLocal("2028-03-26 00:59", "2028-03-26 01:59");
            AssertLocal("2028-03-26 01:00", "2028-03-26 03:00");
            AssertLocal("2028-10-29 01:00", "2028-10-29 02:00");
        }

        /// <summary>02:30 does not exist on the day of the spring change: the first minute that exists is used, 03:00.</summary>
        [TestMethod]
        public void TimeSkippedInSpring_BecomesTheFirstOneThatExists()
        {
            AssertUtc("2027-03-28 01:59", "2027-03-28 00:59");
            AssertUtc("2027-03-28 02:00", "2027-03-28 01:00");
            AssertUtc("2027-03-28 02:30", "2027-03-28 01:00");
            AssertUtc("2027-03-28 03:00", "2027-03-28 01:00");
            AssertUtc("2027-03-28 03:01", "2027-03-28 01:01");
        }

        /// <summary>02:30 exists twice on the day of the autumn change: the first one is used, never both.</summary>
        [TestMethod]
        public void TimeRepeatedInAutumn_IsTheFirstOne()
        {
            AssertUtc("2027-10-31 02:30", "2027-10-31 00:30");
            AssertUtc("2027-10-31 03:00", "2027-10-31 02:00");
        }

        /// <summary>
        /// To the time of the house and back, every hour of a year, with an odd number of ticks: not one tick is lost.
        /// Only the hour repeated in autumn cannot come back.
        /// </summary>
        [TestMethod]
        public void RoundTrip_LosesNoTick()
        {
            DateTime start = TestTime.At("2027-01-01 00:00").AddTicks(12345678901);
            int different = 0;

            for (int i = 0; i < 365 * 24; i++)
            {
                DateTime utc = start.AddHours(i);

                if (HouseTimeZone.Paris.ToUtc(HouseTimeZone.Paris.ToLocal(utc)).Ticks != utc.Ticks)
                {
                    different++;
                }
            }

            Assert.AreEqual(1, different);
        }

        /// <summary>London changes at the same instant as Paris, one hour behind. UTC never changes.</summary>
        [TestMethod]
        public void OtherZones_HaveTheirOwnRules()
        {
            HouseTimeZone london = HouseTimeZone.FindByName("Europe/London")!;
            AssertBothWays(london, "2027-01-15 07:30", "2027-01-15 07:30");
            AssertBothWays(london, "2027-07-15 07:30", "2027-07-15 06:30");
            Assert.AreEqual(At("2027-03-28 01:00").Ticks, london.ToUtc(At("2027-03-28 01:30")).Ticks);
            AssertBothWays(HouseTimeZone.FindByName("UTC")!, "2027-07-15 07:30", "2027-07-15 07:30");
        }

        /// <summary>Names are exact. An unknown one is said to be unknown rather than replaced in silence.</summary>
        [TestMethod]
        public void FindByName_OnlyKnowsExactNames()
        {
            Assert.AreEqual("Europe/Paris", HouseTimeZone.FindByName("Europe/Paris")!.Name);
            Assert.IsNull(HouseTimeZone.FindByName("europe/paris"));
            Assert.IsNull(HouseTimeZone.FindByName(""));
            Assert.IsNull(HouseTimeZone.FindByName(null));
        }

        private static void AssertBothWays(HouseTimeZone zone, string local, string utc)
        {
            Assert.AreEqual(At(utc).Ticks, zone.ToUtc(At(local)).Ticks, local);
            Assert.AreEqual(At(local).Ticks, zone.ToLocal(At(utc)).Ticks, utc);
        }

        private static void AssertLocal(string utc, string local)
        {
            Assert.AreEqual(At(local).Ticks, HouseTimeZone.Paris.ToLocal(At(utc)).Ticks, utc);
        }

        private static void AssertUtc(string local, string utc)
        {
            Assert.AreEqual(At(utc).Ticks, HouseTimeZone.Paris.ToUtc(At(local)).Ticks, local);
        }

        private static DateTime At(string text)
        {
            return TestTime.At(text);
        }
    }
}
