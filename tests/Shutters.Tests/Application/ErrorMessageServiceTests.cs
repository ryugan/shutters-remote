using System;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Application.Implementations;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    [TestClass]
    public class ErrorMessageServiceTests
    {
        private static readonly Shutter Bedroom = new Shutter(new ShutterId(1), "Bedroom");
        private static readonly Shutter Office = new Shutter(new ShutterId(2), "Office");

        // The same failure is explained in the language of the settings, with the name of the shutter and not its
        // address, which nobody wants to hear.
        [TestMethod]
        public void Describe_SpeaksTheLanguageOfTheSettings()
        {
            Exception error = new ShutterCommandException(ErrorCode.ShutterUnreachable, Bedroom.Id);

            Assert.AreEqual(
                "Bedroom ne répond pas. Vérifiez son alimentation, puis réessayez.",
                CreateService(Language.French).Describe(error));
            Assert.AreEqual(
                "Bedroom is not responding. Check its power, then try again.",
                CreateService(Language.English).Describe(error));
        }

        // French has no sentence for a fault here: the English one is said instead of nothing. A sentence that exists
        // in French stays in French.
        [TestMethod]
        public void Describe_SentenceMissingInTheLanguage_IsSaidInEnglish()
        {
            IErrorMessageService service = CreateService(Language.French, new StubErrorTexts());

            Assert.AreEqual("Bedroom injoignable", service.Describe(new ShutterCommandException(ErrorCode.ShutterUnreachable, Bedroom.Id)));
            Assert.AreEqual("Bedroom fault", service.Describe(new ShutterCommandException(ErrorCode.ShutterFault, Bedroom.Id)));
        }

        // Missing in both languages: the general English sentence, never an empty answer.
        [TestMethod]
        public void Describe_SentenceMissingEverywhere_GivesTheGeneralEnglishSentence()
        {
            IErrorMessageService service = CreateService(Language.French, new StubErrorTexts());

            Assert.AreEqual("Unexpected", service.Describe(new ShutterCommandException(ErrorCode.ShutterRefused, Bedroom.Id)));
        }

        // A language number that has no sentence at all behaves like a missing sentence: English.
        [TestMethod]
        public void Describe_LanguageWithoutAnySentence_IsSaidInEnglish()
        {
            Assert.AreEqual(
                "Bedroom reports a fault.",
                CreateService((Language)99).Describe(new ShutterCommandException(ErrorCode.ShutterFault, Bedroom.Id)));
        }

        // The errors of the application name what the person asked for.
        [TestMethod]
        public void Describe_NamesTheGroupTheScenarioOrTheShutter()
        {
            IErrorMessageService service = CreateService(Language.English);

            Assert.AreEqual("The group Garage does not exist.", service.Describe(new ShutterGroupNotFoundException("Garage")));
            Assert.AreEqual("The scenario Party does not exist.", service.Describe(new ScenarioNotFoundException("Party")));
            Assert.AreEqual("Bedroom has no favorite position.", service.Describe(new NoFavoritePositionException(Bedroom)));
            Assert.AreEqual("This shutter is not configured.", service.Describe(new ShutterNotFoundException(new ShutterId(99))));
        }

        // A bug or a failure of the firmware is not explained to the person: one general sentence, without any
        // technical text.
        [TestMethod]
        public void Describe_AnyOtherException_GivesAGeneralSentence()
        {
            Assert.AreEqual(
                "Une erreur inattendue s'est produite.",
                CreateService(Language.French).Describe(new NullReferenceException()));
            Assert.AreEqual(
                "Something unexpected went wrong.",
                CreateService(Language.English).Describe(new InvalidOperationException("internal detail")));
        }

        // An order to several shutters explains each failure, and says nothing when everything worked.
        [TestMethod]
        public void DescribeResult_ExplainsEachFailure()
        {
            IErrorMessageService service = CreateService(Language.English);

            Assert.AreEqual("", service.DescribeResult(new GroupCommandResultDto(2, new ShutterFailureDto[0])));
            Assert.AreEqual(
                "Bedroom reports a fault. Office refused the order.",
                service.DescribeResult(new GroupCommandResultDto(2, new ShutterFailureDto[]
                {
                    new ShutterFailureDto(Bedroom, ErrorCode.ShutterFault),
                    new ShutterFailureDto(Office, ErrorCode.ShutterRefused),
                })));
        }

        // When the Zigbee module is down, every shutter fails for the same reason: it is said once, not ten times.
        [TestMethod]
        public void DescribeResult_SaysACommonCauseOnlyOnce()
        {
            string text = CreateService(Language.English).DescribeResult(new GroupCommandResultDto(2, new ShutterFailureDto[]
            {
                new ShutterFailureDto(Bedroom, ErrorCode.ModuleUnreachable),
                new ShutterFailureDto(Office, ErrorCode.ModuleUnreachable),
            }));

            Assert.AreEqual("The Zigbee module of the box is not responding. Restart the box.", text);
        }

        // The radio stops during "close everything": the first shutters are reported one by one, the last one reveals
        // that none can be reached. Only that is said, but a fault reported by a shutter is still worth hearing.
        [TestMethod]
        public void DescribeResult_NoShutterReachable_ReplacesTheUnreachableOnes()
        {
            string text = CreateService(Language.French).DescribeResult(new GroupCommandResultDto(3, new ShutterFailureDto[]
            {
                new ShutterFailureDto(Bedroom, ErrorCode.ShutterFault),
                new ShutterFailureDto(Bedroom, ErrorCode.ShutterUnreachable),
                new ShutterFailureDto(Office, ErrorCode.NoShutterReachable),
            }));

            Assert.AreEqual(
                "Bedroom signale une panne. Aucun volet ne répond. Débranchez puis rebranchez le boîtier. "
                + "Si rien ne change, vérifiez l'alimentation des volets.",
                text);
        }

        private static IErrorMessageService CreateService(Language language, IErrorTexts? texts = null)
        {
            return new ErrorMessageService(
                new StubSettingsRepository(language),
                new InMemoryShutterRepository(new Shutter[] { Bedroom, Office }),
                texts ?? new ErrorTexts());
        }
    }
}
