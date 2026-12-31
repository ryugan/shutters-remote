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
            const string Prefix = "Réglages illisibles, anglais et Europe/Paris utilisés : ";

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

        /// <summary>
        /// The time zone is read from the file. Without the file, or without a zone, the house is in Paris.
        /// </summary>
        [TestMethod]
        public void TimeZone_IsReadAndParisByDefault()
        {
            AssertTimeZone("Europe/London", "{\"schemaVersion\":1,\"timeZone\":\"Europe/London\"}", "");
            AssertTimeZone("Europe/Paris", ExampleConfiguration.Settings, "");
            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1}", "");
            AssertTimeZone("Europe/Paris", null, "");
        }

        /// <summary>An unknown zone means Paris, and the console gives the possible values. The language is kept.</summary>
        [TestMethod]
        public void UnknownTimeZone_MeansParisAndSaysWhy()
        {
            const string Suffix = " », Europe/Paris utilisé. Fuseaux possibles : Europe/Paris, Europe/London, UTC.\n";

            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1,\"timeZone\":\"Mars\"}", "Fuseau inconnu « Mars" + Suffix);
            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1,\"timeZone\":2}", "Fuseau inconnu « 2" + Suffix);
            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1,\"timeZone\":null}", "Fuseau inconnu « " + Suffix);
            AssertLanguage(
                Language.French,
                "{\"schemaVersion\":1,\"language\":\"fr\",\"timeZone\":\"Mars\"}",
                "Fuseau inconnu « Mars" + Suffix);
        }

        private static void AssertTimeZone(string expected, string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            Settings settings = new JsonSettingsRepository(new StubConfigurationSource(text), display).Get();

            Assert.AreEqual(expected, settings.TimeZone.Name);
            Assert.AreEqual(messages, display.AllMessages);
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
