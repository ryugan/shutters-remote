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
            const string Prefix = "Attention : settings.json était illisible, passage sur les valeurs par défaut (en, Europe/Paris, sans position) pour la continuité de service : ";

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
            const string Prefix = "Attention : le paramétrage de timeZone (« ";
            const string Suffix = " ») était inconnu, passage sur la valeur par défaut « Europe/Paris » pour la continuité de service. Attendu : Europe/Paris, Europe/London ou UTC.\n";

            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1,\"timeZone\":\"Mars\"}", Prefix + "Mars" + Suffix);
            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1,\"timeZone\":2}", Prefix + "2" + Suffix);
            AssertTimeZone("Europe/Paris", "{\"schemaVersion\":1,\"timeZone\":null}", Prefix + Suffix);
            AssertLanguage(
                Language.French,
                "{\"schemaVersion\":1,\"language\":\"fr\",\"timeZone\":\"Mars\"}",
                Prefix + "Mars" + Suffix);
        }

        /// <summary>
        /// The position keeps every digit written in the file. A reading in float would change the last ones, and the
        /// time of the sun with them. Whole and negative numbers are accepted.
        /// </summary>
        [TestMethod]
        public void Location_KeepsEveryDigit()
        {
            AssertLocation(48.8566, 2.3522, "{\"latitude\":48.8566,\"longitude\":2.3522}");
            AssertLocation(48.856614123, -0.127758321, "{\"latitude\":48.856614123,\"longitude\":-0.127758321}");
            AssertLocation(45, -1, "{\"latitude\":45,\"longitude\":-1}");
            AssertLocation(-90, 180, "{\"latitude\":-90.0,\"longitude\":180.0}");
            Assert.IsNull(Load("{\"schemaVersion\":1}", "").Location);
            Assert.IsNull(Load(null, "").Location);
            Assert.AreEqual(48.8566, Load(ExampleConfiguration.Settings, "").Location!.Latitude);
        }

        /// <summary>
        /// A wrong position is ignored with a sentence that does not show it: it says where the house is.
        /// </summary>
        [TestMethod]
        public void InvalidLocation_IsIgnoredWithoutShowingIt()
        {
            string[] values =
            [
                "null",
                "\"Paris\"",
                "{}",
                "{\"latitude\":48.8}",
                "{\"latitude\":\"48.8\",\"longitude\":2}",
                "{\"latitude\":91,\"longitude\":2}",
                "{\"latitude\":48,\"longitude\":-181}",
            ];

            foreach (string value in values)
            {
                Assert.IsNull(
                    Load(
                        "{\"schemaVersion\":1,\"location\":" + value + "}",
                        "Attention : le paramétrage de location était inconnu, passage sur la valeur par défaut « sans position » pour la continuité de service. Attendu : latitude de -90 à 90 et longitude de -180 à 180.\n").Location,
                    value);
            }
        }

        private static void AssertLocation(double latitude, double longitude, string value)
        {
            Location location = Load("{\"schemaVersion\":1,\"location\":" + value + "}", "").Location!;

            Assert.IsTrue(latitude == location.Latitude, value);
            Assert.IsTrue(longitude == location.Longitude, value);
        }

        private static Settings Load(string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            Settings settings = new JsonSettingsRepository(new StubConfigurationSource(text), display).Get();

            Assert.AreEqual(messages, display.AllMessages);
            return settings;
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
                "Attention : le paramétrage de language (« " + shown
                    + " ») était inconnu, passage sur la valeur par défaut « en » pour la continuité de service. Attendu : fr ou en.\n");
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
