using nanoFramework.TestFramework;

namespace Shutters.Tests
{
    [TestClass]
    public class SmokeTests
    {
        // Proves that the test runner works on the virtual device. If this one fails, look at the tooling, not
        // at the code.
        [TestMethod]
        public void TestRunner_RunsATest()
        {
            Assert.IsTrue(true);
        }
    }
}
