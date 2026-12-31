using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Infrastructure.Tests
{
    [TestClass]
    public class TraceLineTests
    {
        /// <summary>Without the date, a line still says how long after the start it was written, to the millisecond.</summary>
        [TestMethod]
        public void UnknownTime_GivesTheElapsedTimeOnly()
        {
            AssertTime("+0.000s", TimeSpan.Zero);
            AssertTime("+12.005s", TimeSpan.FromMilliseconds(12005));
            AssertTime("+90061.000s", TimeSpan.FromSeconds(90061));
        }

        /// <summary>With the date, the line can be compared with what happened in the house. "Z" says that it is UTC.</summary>
        [TestMethod]
        public void KnownTime_IsAdded()
        {
            Assert.AreEqual(
                "[+1.500s 2027-01-01 06:30:05Z][ERROR][ScheduleWatch] : bogue",
                TraceLine.Format(
                    TimeSpan.FromMilliseconds(1500), new DateTime(2027, 1, 1, 6, 30, 5), LogLevel.Error, "ScheduleWatch", "bogue"));
        }

        /// <summary>Each level has its own word: nanoFramework would write the number of the enum.</summary>
        [TestMethod]
        public void Level_IsAWord()
        {
            AssertLevel("DEBUG", LogLevel.Debug);
            AssertLevel("INFORMATION", LogLevel.Information);
            AssertLevel("WARNING", LogLevel.Warning);
            AssertLevel("ERROR", LogLevel.Error);
            AssertLevel("CRITICAL", LogLevel.Critical);
        }

        private static void AssertTime(string expected, TimeSpan elapsed)
        {
            Assert.AreEqual(
                "[" + expected + "][DEBUG][Test] : message",
                TraceLine.Format(elapsed, FakeClock.WithoutTime().UtcNow, LogLevel.Debug, "Test", "message"));
        }

        private static void AssertLevel(string expected, LogLevel level)
        {
            Assert.AreEqual(
                "[+0.000s][" + expected + "][Test] : message",
                TraceLine.Format(TimeSpan.Zero, FakeClock.WithoutTime().UtcNow, level, "Test", "message"));
        }
    }
}
