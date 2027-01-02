using System;
using Microsoft.Extensions.DependencyInjection;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>
    /// These tests do not check our code. They check limits of nanoFramework that our code works around, listed in
    /// docs/WORKAROUNDS.md. Each test passes as long as the limit is there. A
    /// failure after an update is good news: the code named in its comment can become simpler. What would stop the whole
    /// run is in scripts/check-framework-limits.ps1, and the limits of the JSON library are in
    /// <see cref="JsonScenarioRepositoryTests"/>.
    /// </summary>
    [TestClass]
    public class FrameworkLimitTests
    {
        /// <summary>
        /// Limit of nanoFramework.CoreLibrary: an empty place of an array of texts is not null. Worked around by a bool[]
        /// next to the texts.
        /// </summary>
        [TestMethod]
        public void EmptyPlaceOfAnArrayOfTexts_IsNotNull()
        {
            string?[] texts = new string?[2];
            string? text = texts[1];

            Assert.IsFalse(texts[1] == null, "lu directement");
            Assert.IsFalse(text == null, "lu dans une variable");
        }

        /// <summary>
        /// Limit of nanoFramework.DependencyInjection: a number, a text or a duration that nobody registered is filled with
        /// its default value, without an error. Worked around by the options classes, such as MoveWatchOptions.
        /// </summary>
        [TestMethod]
        public void Container_FillsSimpleValuesWithoutAWord()
        {
            using (ServiceProvider provider = new ServiceCollection()
                .AddSingleton(typeof(SimpleValues), typeof(SimpleValues))
                .BuildServiceProvider())
            {
                SimpleValues values = (SimpleValues)provider.GetService(typeof(SimpleValues));

                Assert.AreEqual(0, values.Number);
                Assert.AreEqual(0L, values.Duration.Ticks);
                Assert.IsTrue(string.IsNullOrEmpty(values.Text));
            }
        }

        /// <summary>
        /// Limit of nanoFramework.CoreLibrary: an enum gives its number, not its name. Worked around by a switch in
        /// TraceLine.
        /// </summary>
        [TestMethod]
        public void Enum_GivesItsNumber()
        {
            Assert.AreEqual("3", LogLevel.Warning.ToString());
        }

        /// <summary>Limit of nanoFramework.CoreLibrary: there is no time zone. Worked around by HouseTimeZone.</summary>
        [TestMethod]
        public void TimeZones_DoNotExist()
        {
            Assert.IsNotNull(Type.GetType("System.DateTime"));
            Assert.IsNull(Type.GetType("System.TimeZoneInfo"));
        }

        private sealed class SimpleValues
        {
            public SimpleValues(int number, string text, TimeSpan duration)
            {
                Number = number;
                Text = text;
                Duration = duration;
            }

            public int Number { get; }

            public string Text { get; }

            public TimeSpan Duration { get; }
        }
    }
}
