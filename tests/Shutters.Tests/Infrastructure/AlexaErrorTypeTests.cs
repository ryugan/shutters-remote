using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class AlexaErrorTypeTests
    {
        /// <summary>
        /// Alexa only accepts the types of its own list, and chooses its sentence from the type. Each of our causes
        /// gives the closest one, so that Alexa does not answer "something went wrong" to everything.
        /// </summary>
        [TestMethod]
        public void FromCode_GivesTheClosestAlexaType()
        {
            Assert.AreEqual("ENDPOINT_UNREACHABLE", AlexaErrorType.FromCode(ErrorCode.ShutterUnreachable));
            Assert.AreEqual("BRIDGE_UNREACHABLE", AlexaErrorType.FromCode(ErrorCode.ModuleUnreachable));
            Assert.AreEqual("BRIDGE_UNREACHABLE", AlexaErrorType.FromCode(ErrorCode.NetworkUnavailable));
            Assert.AreEqual("BRIDGE_UNREACHABLE", AlexaErrorType.FromCode(ErrorCode.NoShutterReachable));
            Assert.AreEqual("HARDWARE_MALFUNCTION", AlexaErrorType.FromCode(ErrorCode.ShutterFault));
            Assert.AreEqual("INVALID_DIRECTIVE", AlexaErrorType.FromCode(ErrorCode.ShutterNotSupported));
            Assert.AreEqual("INVALID_VALUE", AlexaErrorType.FromCode(ErrorCode.NoFavoritePosition));
            Assert.AreEqual("NOT_CALIBRATED", AlexaErrorType.FromCode(ErrorCode.PositionUnknown));
            Assert.AreEqual("NO_SUCH_ENDPOINT", AlexaErrorType.FromCode(ErrorCode.ShutterNotFound));
            Assert.AreEqual("NO_SUCH_ENDPOINT", AlexaErrorType.FromCode(ErrorCode.GroupNotFound));
            Assert.AreEqual("NO_SUCH_ENDPOINT", AlexaErrorType.FromCode(ErrorCode.ScenarioNotFound));
        }

        /// <summary>Alexa has no type for a plain refusal: like a surprise, it is an internal error.</summary>
        [TestMethod]
        public void FromCode_WithoutACloseType_IsAnInternalError()
        {
            Assert.AreEqual("INTERNAL_ERROR", AlexaErrorType.FromCode(ErrorCode.ShutterRefused));
            Assert.AreEqual("INTERNAL_ERROR", AlexaErrorType.FromCode(ErrorCode.Unexpected));
        }
    }
}
