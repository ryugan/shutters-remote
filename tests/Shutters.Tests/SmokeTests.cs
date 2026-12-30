using nanoFramework.TestFramework;

namespace Shutters.Tests
{
    [TestClass]
    public class SmokeTests
    {
        /// <summary>
        /// Proves that the test runner works on the virtual device. If this one fails, look at the tooling, not at the
        /// code.
        /// </summary>
        [TestMethod]
        public void TestRunner_RunsATest()
        {
            Assert.IsTrue(true);
        }
    }
}
