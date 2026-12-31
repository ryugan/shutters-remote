using System;
using System.IO;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>
    /// A date converted, converted back, and again: a small loss would add up. Ours must not lose one tick, a tenth of
    /// a microsecond. The dates have an odd number of ticks, so that any rounding shows.
    /// </summary>
    [TestClass]
    public class DateRoundTripTests
    {
        private const string Path = @"I:\drift.state.json";
        private const int OddTicks = 1234567;

        /// <summary>"07:30" read, written, read again, ten times for each minute of the day.</summary>
        [TestMethod]
        public void TimeOfDay_DoesNotDrift()
        {
            DateTime midnight = TestTime.At("2027-01-15 00:00");
            int wrong = 0;

            for (int i = 0; i < 24 * 60; i++)
            {
                string start = (i / 60).ToString("D2") + ":" + (i % 60).ToString("D2");
                string text = start;

                for (int j = 0; j < 10; j++)
                {
                    ConfigurationTime.TryReadTimeOfDay(text, out TimeSpan time);
                    text = (midnight + time).ToString("HH:mm");
                }

                wrong += text == start ? 0 : 1;
            }

            Assert.AreEqual(0, wrong);
        }

        /// <summary>UTC to Paris and back a thousand times, in winter, in summer and right after both changes.</summary>
        [TestMethod]
        public void TimeZone_DoesNotDrift()
        {
            foreach (string text in new string[] { "2027-01-15 06:30", "2027-07-15 05:30", "2027-03-28 01:00", "2027-10-31 01:00" })
            {
                DateTime start = TestTime.At(text).AddTicks(OddTicks);

                // The hour repeated in autumn comes back as the first of the two, and stays there.
                DateTime first = HouseTimeZone.Paris.ToUtc(HouseTimeZone.Paris.ToLocal(start));
                DateTime date = first;

                for (int i = 0; i < 1000; i++)
                {
                    date = HouseTimeZone.Paris.ToUtc(HouseTimeZone.Paris.ToLocal(date));
                }

                Assert.AreEqual(first.Ticks, date.Ticks, text);
                Assert.AreEqual(text == "2027-10-31 01:00" ? -TimeSpan.TicksPerHour : 0L, first.Ticks - start.Ticks, text);
            }
        }

        /// <summary>The last check written to the file and read again, as after fifty power cuts.</summary>
        [TestMethod]
        public void SavedDate_DoesNotDrift()
        {
            RecordingStatusDisplay display = new();
            JsonScheduleStateRepository repository = new(Path, display);
            DateTime start = TestTime.At("2027-01-15 06:30").AddTicks(OddTicks);
            DateTime date = start;

            try
            {
                for (int i = 0; i < 50; i++)
                {
                    repository.Save(new ScheduleState(false, false, date));
                    date = repository.Load().LastCheck;
                }
            }
            finally
            {
                File.Delete(Path);
            }

            Assert.AreEqual(start.Ticks, date.Ticks);
            Assert.AreEqual("", display.AllMessages);
        }

        /// <summary>
        /// What we avoid, measured: the same date carried a thousand times by a number of days since 2000. A double
        /// loses one tick, a float 28 seconds. If this changes, the rule of the build script can be looked at again.
        /// </summary>
        [TestMethod]
        public void FloatingPointDate_Drifts()
        {
            DateTime origin = new(2000, 1, 1);
            DateTime start = TestTime.At("2027-01-15 06:30").AddTicks(OddTicks);
            DateTime byDouble = start;
            DateTime byFloat = start;

            for (int i = 0; i < 1000; i++)
            {
                byDouble = origin.AddDays((byDouble - origin).TotalDays);
                byFloat = origin.AddDays((float)(byFloat - origin).TotalDays);
            }

            long doubleDrift = (byDouble - start).Ticks;
            long floatDrift = (start - byFloat).Ticks;
            Assert.IsTrue(doubleDrift >= -10 && doubleDrift <= 10, doubleDrift.ToString());
            Assert.IsTrue(floatDrift > 20 * TimeSpan.TicksPerSecond && floatDrift < TimeSpan.TicksPerMinute, floatDrift.ToString());
        }
    }
}
