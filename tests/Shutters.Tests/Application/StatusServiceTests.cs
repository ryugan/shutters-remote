using nanoFramework.TestFramework;
using Shutters.Application.Implementations;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    [TestClass]
    public class StatusServiceTests
    {
        // At startup, the device shows exactly one message: "Hello World".
        [TestMethod]
        public void ShowStartup_ShowsHelloWorld()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            new StatusService(display).ShowStartup();

            Assert.AreEqual(1, display.Count);
            Assert.AreEqual("Hello World", display.LastMessage);
        }
    }
}
