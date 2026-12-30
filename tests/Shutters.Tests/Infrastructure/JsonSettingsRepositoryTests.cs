using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonSettingsRepositoryTests
    {
        /// <summary>The two supported languages are read from the file.</summary>
        [TestMethod]
        public void Language_IsRead()
        {
            AssertLanguage(Language.French, "{\"schemaVersion\":1,\"language\":\"fr\"}", "");
            AssertLanguage(Language.English, "{\"schemaVersion\":1,\"language\":\"en\"}", "");
        }

        /// <summary>The delivered example file is in English and loads without any message.</summary>
        [TestMethod]
        public void ExampleFile_IsValid()
        {
            AssertLanguage(Language.English, ExampleConfiguration.Settings, "");
        }

        /// <summary>
        /// The settings are optional: without the file, or without a language, the device speaks English.
        /// </summary>
        [TestMethod]
        public void MissingFileOrLanguage_MeansEnglish()
        {
            AssertLanguage(Language.English, null, "");
            AssertLanguage(Language.English, "{\"schemaVersion\":1}", "");
        }

        /// <summary>
        /// An empty, cut or unusable file never stops the device: it speaks English and says what is wrong.
        /// </summary>
        [TestMethod]
        public void EmptyOrUnreadableFile_MeansEnglishAndSaysWhy()
        {
            const string Prefix = "Réglages illisibles, anglais utilisé : ";

            AssertLanguage(Language.English, "", Prefix + "JSON invalide.\n");
            AssertLanguage(Language.English, "   ", Prefix + "JSON invalide.\n");
            AssertLanguage(Language.English, "null", Prefix + "JSON invalide.\n");
            AssertLanguage(Language.English, "{\"schemaVersion\":1,\"langu", Prefix + "JSON invalide.\n");
            AssertLanguage(
                Language.English,
                "{\"language\":\"fr\"}",
                Prefix + "schemaVersion absent ou non pris en charge, attendu 1.\n");
        }

        /// <summary>
        /// A language that does not exist, an empty one or something that is not a text: English, and the console gives
        /// the possible values.
        /// </summary>
        [TestMethod]
        public void UnknownLanguage_MeansEnglishAndSaysWhy()
        {
            AssertUnknownLanguage("\"de\"", "de");
            AssertUnknownLanguage("\"FR\"", "FR");
            AssertUnknownLanguage("\"\"", "");
            AssertUnknownLanguage("null", "");
            AssertUnknownLanguage("5", "5");
        }

        private static void AssertUnknownLanguage(string value, string shown)
        {
            AssertLanguage(
                Language.English,
                "{\"schemaVersion\":1,\"language\":" + value + "}",
                "Langue inconnue « " + shown + " », anglais utilisé. Langues possibles : fr, en.\n");
        }

        private static void AssertLanguage(Language expected, string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            Settings settings = new JsonSettingsRepository(new StubConfigurationSource(text), display).Get();

            Assert.AreEqual((int)expected, (int)settings.Language, text ?? "null");
            Assert.AreEqual(messages, display.AllMessages);
        }
    }
}
