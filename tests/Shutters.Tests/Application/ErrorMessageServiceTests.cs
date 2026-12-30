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
        private static readonly Shutter Bedroom = new(new ShutterId(1), "Bedroom");
        private static readonly Shutter Office = new(new ShutterId(2), "Office");

        /// <summary>
        /// The same failure is explained in the language of the settings, with the name of the shutter and not its
        /// address, which nobody wants to hear.
        /// </summary>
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

        /// <summary>
        /// French has no sentence for a fault here: the English one is said instead of nothing. A sentence that exists
        /// in French stays in French.
        /// </summary>
        [TestMethod]
        public void Describe_SentenceMissingInTheLanguage_IsSaidInEnglish()
        {
            IErrorMessageService service = CreateService(Language.French, new StubErrorTexts());

            Assert.AreEqual("Bedroom injoignable", service.Describe(new ShutterCommandException(ErrorCode.ShutterUnreachable, Bedroom.Id)));
            Assert.AreEqual("Bedroom fault", service.Describe(new ShutterCommandException(ErrorCode.ShutterFault, Bedroom.Id)));
        }

        /// <summary>Missing in both languages: the general English sentence, never an empty answer.</summary>
        [TestMethod]
        public void Describe_SentenceMissingEverywhere_GivesTheGeneralEnglishSentence()
        {
            IErrorMessageService service = CreateService(Language.French, new StubErrorTexts());

            Assert.AreEqual("Unexpected", service.Describe(new ShutterCommandException(ErrorCode.ShutterRefused, Bedroom.Id)));
        }

        /// <summary>A language number that has no sentence at all behaves like a missing sentence: English.</summary>
        [TestMethod]
        public void Describe_LanguageWithoutAnySentence_IsSaidInEnglish()
        {
            Assert.AreEqual(
                "Bedroom reports a fault.",
                CreateService((Language)99).Describe(new ShutterCommandException(ErrorCode.ShutterFault, Bedroom.Id)));
        }

        /// <summary>The errors of the application name what the person asked for.</summary>
        [TestMethod]
        public void Describe_NamesTheGroupTheScenarioOrTheShutter()
        {
            IErrorMessageService service = CreateService(Language.English);

            Assert.AreEqual("The group Garage does not exist.", service.Describe(new ShutterGroupNotFoundException("Garage")));
            Assert.AreEqual("The scenario Party does not exist.", service.Describe(new ScenarioNotFoundException("Party")));
            Assert.AreEqual("Bedroom has no favorite position.", service.Describe(new NoFavoritePositionException(Bedroom)));
            Assert.AreEqual("This shutter is not configured.", service.Describe(new ShutterNotFoundException(new ShutterId(99))));
        }

        /// <summary>
        /// A bug or a failure of the firmware is not explained to the person: one general sentence, without any
        /// technical text.
        /// </summary>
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

        /// <summary>
        /// An order to several shutters explains each failure, and says nothing when everything worked.
        /// </summary>
        [TestMethod]
        public void DescribeResult_ExplainsEachFailure()
        {
            IErrorMessageService service = CreateService(Language.English);

            Assert.AreEqual("", service.DescribeResult(new GroupCommandResultDto(2, [])));
            Assert.AreEqual(
                "Bedroom reports a fault. Office refused the order.",
                service.DescribeResult(new GroupCommandResultDto(2,
                [
                    new(Bedroom, ErrorCode.ShutterFault),
                    new(Office, ErrorCode.ShutterRefused),
                ])));
        }

        /// <summary>
        /// When the Zigbee module is down, every shutter fails for the same reason: it is said once, not ten times.
        /// </summary>
        [TestMethod]
        public void DescribeResult_SaysACommonCauseOnlyOnce()
        {
            string text = CreateService(Language.English).DescribeResult(new GroupCommandResultDto(2,
            [
                new(Bedroom, ErrorCode.ModuleUnreachable),
                new(Office, ErrorCode.ModuleUnreachable),
            ]));

            Assert.AreEqual("The Zigbee module of the box is not responding. Restart the box.", text);
        }

        /// <summary>
        /// The radio stops during "close everything": the first shutters are reported one by one, the last one reveals
        /// that none can be reached. Only that is said, but a fault reported by a shutter is still worth hearing.
        /// </summary>
        [TestMethod]
        public void DescribeResult_NoShutterReachable_ReplacesTheUnreachableOnes()
        {
            string text = CreateService(Language.French).DescribeResult(new GroupCommandResultDto(3,
            [
                new(Bedroom, ErrorCode.ShutterFault),
                new(Bedroom, ErrorCode.ShutterUnreachable),
                new(Office, ErrorCode.NoShutterReachable),
            ]));

            Assert.AreEqual(
                "Bedroom signale une panne. Aucun volet ne répond. Débranchez puis rebranchez le boîtier. "
                + "Si rien ne change, vérifiez l'alimentation des volets.",
                text);
        }

        /// <summary>
        /// A shutter stopped on the way is explained with both positions and what to check. It does not say for sure that
        /// something is in the way: a person who pressed stop on the wall remote looks the same from here.
        /// </summary>
        [TestMethod]
        public void DescribeBlocked_GivesBothPositionsInTheLanguageOfTheSettings()
        {
            ShutterBlockedEventArgs blocked = new(Bedroom, Position.Closed, new Position(40), true);

            Assert.AreEqual(
                "Bedroom est à 40 % au lieu de 0 %. Si personne n'a arrêté ce volet, cherchez un obstacle sur son passage.",
                CreateService(Language.French).DescribeBlocked(blocked));
            Assert.AreEqual(
                "Bedroom is at 40% instead of 0%. If nobody stopped this shutter, look for something in its way.",
                CreateService(Language.English).DescribeBlocked(blocked));
        }

        /// <summary>A shutter that never moved is not told like an obstacle: the motor may be the cause.</summary>
        [TestMethod]
        public void DescribeBlocked_NeverMoved_AlsoSuspectsTheMotor()
        {
            ShutterBlockedEventArgs blocked = new(Bedroom, Position.Closed, Position.Open, false);

            Assert.AreEqual(
                "Bedroom n'a pas bougé et reste à 100 % au lieu de 0 %. "
                + "Vérifiez que rien ne retient ce volet, sinon son moteur est peut-être en panne.",
                CreateService(Language.French).DescribeBlocked(blocked));
            Assert.AreEqual(
                "Bedroom did not move and is still at 100% instead of 0%. "
                + "Check that nothing is holding this shutter, otherwise its motor may be faulty.",
                CreateService(Language.English).DescribeBlocked(blocked));
        }

        /// <summary>Missing in French or in an unknown language: English is said, never an empty answer.</summary>
        [TestMethod]
        public void DescribeBlocked_SentenceMissing_IsSaidInEnglish()
        {
            ShutterBlockedEventArgs blocked = new(Bedroom, Position.Closed, new Position(40), true);

            Assert.AreEqual("Bedroom blocked", CreateService(Language.French, new StubErrorTexts()).DescribeBlocked(blocked));
            Assert.AreNotEqual("", CreateService((Language)99).DescribeBlocked(blocked));
        }

        private static IErrorMessageService CreateService(Language language, IErrorTexts? texts = null)
        {
            return new ErrorMessageService(
                new StubSettingsRepository(language),
                new InMemoryShutterRepository([Bedroom, Office]),
                texts ?? new ErrorTexts());
        }
    }
}
