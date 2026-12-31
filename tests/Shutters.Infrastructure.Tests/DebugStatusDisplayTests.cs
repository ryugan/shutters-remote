using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Infrastructure.Tests
{
    [TestClass]
    public class DebugStatusDisplayTests
    {
        /// <summary>
        /// The details stay hidden until the debug mode asks for them: each order writes several. The rest is always
        /// shown.
        /// </summary>
        [TestMethod]
        public void Details_AreOnlyShownInDebugMode()
        {
            KeepingDebugStatusDisplay display = new(FakeClock.WithoutTime());

            display.ShowMessage(LogLevel.Debug, "Test", "a");
            display.ShowMessage(LogLevel.Information, "Test", "b");
            Assert.AreEqual("[+0.000s][INFORMATION][Test] : b\n", display.Lines);

            display.ShowsDetails = true;
            display.ShowMessage(LogLevel.Debug, "Test", "c");
            Assert.AreEqual("[+0.000s][INFORMATION][Test] : b\n[+0.000s][DEBUG][Test] : c\n", display.Lines);
        }

        private sealed class KeepingDebugStatusDisplay : DebugStatusDisplay
        {
            public KeepingDebugStatusDisplay(FakeClock clock)
                : base(clock)
            {
            }

            public string Lines { get; private set; } = "";

            protected override void Write(string line)
            {
                Lines += line + "\n";
            }
        }
    }
}
