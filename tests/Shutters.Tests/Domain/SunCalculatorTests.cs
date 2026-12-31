using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Domain
{
    /// <summary>
    /// The expected times come from a separate program with the same reference equations, and agree with the usual
    /// almanacs: in Paris, 05:47 and 21:58 for the longest day.
    /// </summary>
    [TestClass]
    public class SunCalculatorTests
    {
        private static readonly Location Paris = new(48.8566, 2.3522);
        private static readonly Location London = new(51.5074, -0.1278);
        private static readonly Location Nice = new(43.7102, 7.262);

        // City, year, month, day, then dawn, sunrise, sunset and dusk in minutes since midnight, in UTC. Numbers rather
        // than texts: the texts of a nanoFramework assembly are limited to 64 KB in all.
        private static readonly int[] Reference =
        [
            0, 2027, 1, 11, 425, 461, 976, 1012,
            0, 2027, 2, 10, 395, 428, 1023, 1056,
            0, 2027, 3, 10, 344, 375, 1068, 1099,
            0, 2027, 4, 11, 276, 308, 1116, 1149,
            0, 2027, 5, 11, 218, 255, 1160, 1197,
            0, 2027, 6, 10, 185, 227, 1193, 1235,
            0, 2027, 7, 11, 198, 239, 1193, 1234,
            0, 2027, 8, 10, 240, 276, 1155, 1191,
            0, 2027, 9, 11, 289, 321, 1093, 1125,
            0, 2027, 10, 10, 331, 363, 1032, 1063,
            0, 2027, 11, 10, 377, 411, 977, 1011,
            0, 2027, 12, 10, 416, 453, 954, 991,
            0, 2028, 2, 10, 395, 428, 1022, 1055,
            0, 2028, 8, 11, 243, 278, 1152, 1188,
            0, 2060, 2, 11, 393, 426, 1024, 1057,
            0, 2060, 8, 10, 242, 277, 1154, 1189,
            0, 2099, 2, 10, 394, 427, 1023, 1056,
            0, 2099, 8, 10, 241, 277, 1154, 1190,
            1, 2027, 1, 10, 444, 483, 973, 1012,
            1, 2027, 2, 10, 409, 444, 1026, 1061,
            1, 2027, 3, 11, 351, 384, 1078, 1111,
            1, 2027, 4, 10, 282, 316, 1128, 1163,
            1, 2027, 5, 10, 217, 257, 1178, 1218,
            1, 2027, 6, 10, 177, 224, 1216, 1263,
            1, 2027, 7, 10, 189, 235, 1216, 1262,
            1, 2027, 8, 10, 239, 278, 1173, 1212,
            1, 2027, 9, 10, 293, 327, 1107, 1141,
            1, 2027, 10, 12, 345, 379, 1034, 1068,
            1, 2027, 11, 10, 393, 429, 979, 1015,
            1, 2027, 12, 11, 436, 476, 951, 991,
            1, 2028, 2, 11, 408, 443, 1027, 1062,
            1, 2028, 8, 10, 240, 279, 1172, 1210,
            1, 2060, 2, 10, 409, 444, 1026, 1061,
            1, 2060, 8, 11, 243, 281, 1169, 1207,
            1, 2099, 2, 10, 408, 443, 1027, 1062,
            1, 2099, 8, 11, 242, 280, 1170, 1208,
            2, 2027, 1, 11, 391, 423, 974, 1007,
            2, 2027, 2, 10, 367, 397, 1014, 1044,
            2, 2027, 3, 11, 322, 351, 1052, 1080,
            2, 2027, 4, 10, 268, 297, 1088, 1118,
            2, 2027, 5, 10, 219, 252, 1124, 1156,
            2, 2027, 6, 10, 193, 229, 1152, 1188,
            2, 2027, 7, 13, 206, 241, 1152, 1187,
            2, 2027, 8, 10, 238, 269, 1123, 1154,
            2, 2027, 9, 10, 275, 304, 1071, 1100,
            2, 2027, 10, 10, 310, 339, 1017, 1045,
            2, 2027, 11, 13, 351, 382, 968, 999,
            2, 2027, 12, 10, 381, 413, 954, 986,
            2, 2028, 2, 11, 366, 396, 1015, 1045,
            2, 2028, 8, 13, 242, 274, 1117, 1148,
            2, 2060, 2, 10, 367, 397, 1014, 1044,
            2, 2060, 8, 10, 239, 271, 1121, 1153,
            2, 2099, 2, 14, 361, 391, 1020, 1049,
            2, 2099, 8, 11, 240, 271, 1120, 1152,
        ];

        /// <summary>Both solstices, an equinox and a winter day, east and west of Greenwich, to the minute.</summary>
        [TestMethod]
        public void KnownDays_AreRightToTheMinute()
        {
            AssertDay(Paris, "2027-01-15", "07:03 07:39 16:21 16:57");
            AssertDay(Paris, "2027-03-20", "05:23 05:54 18:03 18:34");
            AssertDay(Paris, "2027-06-21", "03:04 03:47 19:58 20:41");
            AssertDay(Paris, "2027-12-21", "07:04 07:41 15:56 16:33");
            AssertDay(London, "2027-01-15", "07:21 08:00 16:20 16:59");
            AssertDay(London, "2027-06-21", "02:55 03:43 20:22 21:09");
        }

        /// <summary>
        /// Three cities, every month, a leap year and years far away, to the exact minute. A calculation in float
        /// instead of double, or a rounding in the middle, moves several of these times.
        /// </summary>
        [TestMethod]
        public void ReferenceTable_IsMatchedToTheMinute()
        {
            Location[] cities = [Paris, London, Nice];

            for (int i = 0; i < Reference.Length; i += 8)
            {
                DateTime day = new(Reference[i + 1], Reference[i + 2], Reference[i + 3]);

                for (int j = 0; j < 4; j++)
                {
                    Assert.IsTrue(SunCalculator.TryFind(day, cities[Reference[i]], (SunEvent)j, out DateTime utc));
                    Assert.AreEqual(Reference[i + 4 + j], (int)((utc - day).Ticks / TimeSpan.TicksPerMinute), (i / 8).ToString());
                }
            }
        }

        /// <summary>
        /// Every day of four years: no seconds left over, the four events in order, and never more than three minutes
        /// from one day to the next. A lost digit would show as a jump.
        /// </summary>
        [TestMethod]
        public void EveryDay_IsRoundedAndRegular()
        {
            DateTime start = TestTime.At("2027-01-01 00:00");
            int[] previous = [0, 0, 0, 0];

            for (int i = 0; i < (4 * 365) + 1; i++)
            {
                DateTime day = start.AddDays(i);
                int last = 0;

                for (int j = 0; j < 4; j++)
                {
                    SunCalculator.TryFind(day, Paris, (SunEvent)j, out DateTime utc);
                    long ticks = (utc - day).Ticks;
                    int minutes = (int)(ticks / TimeSpan.TicksPerMinute);
                    int change = minutes - previous[j];

                    if (ticks % TimeSpan.TicksPerMinute != 0
                        || minutes <= last
                        || (i > 0 && (change > 3 || change < -3)))
                    {
                        Assert.IsTrue(false, day.ToString("yyyy-MM-dd") + " " + j.ToString() + " " + minutes.ToString());
                    }

                    previous[j] = minutes;
                    last = minutes;
                }
            }
        }

        /// <summary>
        /// Beyond the polar circle the sun does not set in June nor rise in December: no time, rather than a wrong one.
        /// At the pole itself the equations divide by almost zero.
        /// </summary>
        [TestMethod]
        public void PolarDays_HaveNoSunrise()
        {
            Location north = new(69.65, 18.96);

            Assert.IsFalse(SunCalculator.TryFind(TestTime.At("2027-06-21 00:00"), north, SunEvent.Sunset, out _));
            Assert.IsFalse(SunCalculator.TryFind(TestTime.At("2027-12-21 00:00"), north, SunEvent.Sunrise, out _));
            Assert.IsTrue(SunCalculator.TryFind(TestTime.At("2027-03-20 00:00"), north, SunEvent.Sunrise, out _));
            Assert.IsFalse(SunCalculator.TryFind(TestTime.At("2027-06-21 00:00"), new Location(90, 0), SunEvent.Sunrise, out _));
        }

        /// <summary>A place that is not on Earth cannot exist.</summary>
        [TestMethod]
        public void InvalidLocation_IsRefused()
        {
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Location(90.1, 0));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Location(0, -180.1));
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new Location(double.NaN, 0));
        }

        private static void AssertDay(Location location, string day, string expected)
        {
            string times = "";

            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(SunCalculator.TryFind(TestTime.At(day + " 00:00"), location, (SunEvent)i, out DateTime utc));
                times += utc.ToString("HH:mm") + " ";
            }

            Assert.AreEqual(expected, times.Trim(), day);
        }
    }
}
