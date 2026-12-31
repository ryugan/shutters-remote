using System;
using nanoFramework.TestFramework;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>The border between the texts and numbers of the files and the TimeSpan of the application.</summary>
    [TestClass]
    public class ConfigurationTimeTests
    {
        /// <summary>The 1440 minutes of the day, one by one, to the exact tick.</summary>
        [TestMethod]
        public void EveryTimeOfTheDay_IsReadExactly()
        {
            int wrong = 0;

            for (int i = 0; i < 24 * 60; i++)
            {
                string text = (i / 60).ToString("D2") + ":" + (i % 60).ToString("D2");

                if (!ConfigurationTime.TryReadTimeOfDay(text, out TimeSpan time) || time.Ticks != i * TimeSpan.TicksPerMinute)
                {
                    wrong++;
                }
            }

            Assert.AreEqual(0, wrong);
        }

        /// <summary>Another format is refused rather than guessed, and leaves midnight.</summary>
        [TestMethod]
        public void OtherFormats_AreRefused()
        {
            object?[] values = [null, 730, 7.5, "", "7:30", "07:30:00", "07h30", "24:00", "07:60", "-1:30", "07:3a", " 7:30"];

            foreach (object? value in values)
            {
                Assert.IsFalse(ConfigurationTime.TryReadTimeOfDay(value, out TimeSpan time));
                Assert.AreEqual(0L, time.Ticks);
            }
        }

        /// <summary>
        /// Minutes both ways, negative ones too. A huge number stays huge: it must not turn into a valid one.
        /// </summary>
        [TestMethod]
        public void Minutes_AreReadExactly()
        {
            AssertMinutes(0, 0);
            AssertMinutes(-15, -15);
            AssertMinutes(240, 240);
            AssertMinutes(int.MaxValue, int.MaxValue);
            AssertMinutes(int.MinValue, int.MinValue);
            AssertMinutes(int.MaxValue, 99999999999);
            Assert.IsFalse(ConfigurationTime.TryReadMinutes(1.5, out _));
            Assert.IsFalse(ConfigurationTime.TryReadMinutes("15", out _));
            Assert.IsFalse(ConfigurationTime.TryReadMinutes(null, out _));
        }

        private static void AssertMinutes(long expected, object value)
        {
            Assert.IsTrue(ConfigurationTime.TryReadMinutes(value, out TimeSpan duration));
            Assert.AreEqual(expected * TimeSpan.TicksPerMinute, duration.Ticks);
            Assert.AreEqual(expected.ToString(), ConfigurationTime.ToMinutes(duration));
        }
    }
}
