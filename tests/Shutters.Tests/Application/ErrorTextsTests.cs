using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain.Model;

namespace Shutters.Tests.Application
{
    [TestClass]
    public class ErrorTextsTests
    {
        /// <summary>
        /// Every cause has a sentence in both languages, and the two are different. A cause added later without its
        /// translation fails here, before the user hears English in the middle of French.
        /// </summary>
        [TestMethod]
        public void EveryCode_HasASentenceInBothLanguages()
        {
            IErrorTexts texts = new ErrorTexts();

            for (int code = (int)ErrorCode.Unexpected; code <= (int)ErrorCode.ScenarioNotFound; code++)
            {
                string? french = texts.Find(Language.French, (ErrorCode)code, "Bedroom");
                string? english = texts.Find(Language.English, (ErrorCode)code, "Bedroom");

                Assert.IsNotNull(french, code.ToString());
                Assert.IsNotNull(english, code.ToString());
                Assert.AreNotEqual(french, english, code.ToString());
            }
        }

        /// <summary>A cause without a sentence gives null, which lets the service fall back to English.</summary>
        [TestMethod]
        public void Find_UnknownCode_GivesNull()
        {
            IErrorTexts texts = new ErrorTexts();

            Assert.IsNull(texts.Find(Language.French, (ErrorCode)999, "Bedroom"));
            Assert.IsNull(texts.Find(Language.English, (ErrorCode)999, "Bedroom"));
        }
    }
}
