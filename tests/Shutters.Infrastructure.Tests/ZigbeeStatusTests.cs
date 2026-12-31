using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class ZigbeeStatusTests
    {
        /// <summary>
        /// Success, "received and being processed", and the old "limit reached", which now means success. None of them
        /// may be announced as an error.
        /// </summary>
        [TestMethod]
        public void IsSuccess_AcceptsTheThreeStatusesThatAreNotErrors()
        {
            Assert.IsTrue(ZigbeeStatus.IsSuccess(0x00));
            Assert.IsTrue(ZigbeeStatus.IsSuccess(0x9A));
            Assert.IsTrue(ZigbeeStatus.IsSuccess(0xC4));
            Assert.IsFalse(ZigbeeStatus.IsSuccess(0x01));
            Assert.IsFalse(ZigbeeStatus.IsSuccess(0x94));
        }

        /// <summary>
        /// Each family of Zigbee statuses becomes one cause that a person can understand. The statuses come from the
        /// Zigbee Cluster Library.
        /// </summary>
        [TestMethod]
        public void ToErrorCode_GroupsTheStatusesByCause()
        {
            AssertCode(ErrorCode.ShutterUnreachable, 0x94);
            AssertCode(ErrorCode.ShutterNotSupported, 0x81, 0x82, 0x83, 0x84, 0x86, 0xC3);
            AssertCode(ErrorCode.ShutterFault, 0xC0, 0xC1, 0xC2);
            AssertCode(ErrorCode.ShutterRefused, 0x01, 0x7E, 0x80, 0x85, 0x87, 0x93);
        }

        /// <summary>
        /// A status added later by the standard, or invented by a manufacturer, is still an answer that says no.
        /// </summary>
        [TestMethod]
        public void ToErrorCode_UnknownStatus_IsARefusal()
        {
            AssertCode(ErrorCode.ShutterRefused, 0x42, 0xFF, -1, 1000);
        }

        private static void AssertCode(ErrorCode expected, params int[] statuses)
        {
            foreach (int status in statuses)
            {
                Assert.AreEqual((int)expected, (int)ZigbeeStatus.ToErrorCode(status), status.ToString());
            }
        }
    }
}
