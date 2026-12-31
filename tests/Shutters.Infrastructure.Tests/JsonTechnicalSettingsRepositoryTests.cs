using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonTechnicalSettingsRepositoryTests
    {
        /// <summary>
        /// The number of devices accepted is read from the file: 200 without it, no limit with "*". A value that means
        /// nothing is explained: taken as it is, zero would ignore the whole house.
        /// </summary>
        [TestMethod]
        public void MaxDevices_IsReadAnd200ByDefault()
        {
            AssertMaxDevices(200, null, "");
            AssertMaxDevices(200, ExampleConfiguration.Technical, "");
            AssertMaxDevices(200, "{\"schemaVersion\":1}", "");
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDevices\":null}", "");
            AssertMaxDevices(int.MaxValue, "{\"schemaVersion\":1,\"maxDevices\":\"*\"}", "");
            AssertMaxDevices(1, "{\"schemaVersion\":1,\"maxDevices\":1}", "");
            AssertMaxDevices(75, "{\"schemaVersion\":1,\"maxDevices\":75}", "");
            AssertMaxDevices(500, "{\"schemaVersion\":1,\"maxDevices\":500}", "");
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDevices\":0}", Describe("maxDevices", "0", "200", "nombre entier à partir de 1 ou \"*\""));
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDevices\":-5}", Describe("maxDevices", "-5", "200", "nombre entier à partir de 1 ou \"*\""));
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDevices\":10.5}", Describe("maxDevices", "10.5", "200", "nombre entier à partir de 1 ou \"*\""));
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDevices\":\"75\"}", Describe("maxDevices", "75", "200", "nombre entier à partir de 1 ou \"*\""));
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDevices\":\"\"}", Describe("maxDevices", "", "200", "nombre entier à partir de 1 ou \"*\""));
        }

        /// <summary>An unreadable file never stops the device: it takes the default values and says why.</summary>
        [TestMethod]
        public void UnreadableFile_MeansTheDefaultValuesAndSaysWhy()
        {
            const string Prefix = "Attention : technical.json était illisible, passage sur les valeurs par défaut (maxDevices 200, sendingMode oneByOne, debug false) pour la continuité de service : ";

            AssertMaxDevices(200, "", Prefix + "JSON invalide.\n");
            AssertMaxDevices(200, "{\"schemaVersion\":1,\"maxDev", Prefix + "JSON invalide.\n");
            AssertMaxDevices(200, "{\"maxDevices\":75}", Prefix + "schemaVersion absent ou non pris en charge, attendu 1.\n");
        }

        /// <summary>
        /// The debug mode is off unless the file says "true", since it keeps the processor busy. Anything else than a
        /// boolean is explained.
        /// </summary>
        [TestMethod]
        public void Debug_IsOffUnlessAskedFor()
        {
            AssertDebug(false, null, "");
            AssertDebug(false, ExampleConfiguration.Technical, "");
            AssertDebug(false, "{\"schemaVersion\":1,\"debug\":false}", "");
            AssertDebug(true, "{\"schemaVersion\":1,\"debug\":true}", "");
            AssertDebug(false, "{\"schemaVersion\":1,\"debug\":\"true\"}", Describe("debug", "true", "false", "true ou false"));
            AssertDebug(false, "{\"schemaVersion\":1,\"debug\":1}", Describe("debug", "1", "false", "true ou false"));
            AssertDebug(false, "{\"schemaVersion\":1,\"debug\":null}", Describe("debug", "", "false", "true ou false"));
        }

        /// <summary>
        /// Orders leave in the default mode, one by one, unless the file asks for another mode. A mode that does not
        /// exist is explained, and stays "unknown": the way to send then follows the default mode.
        /// </summary>
        [TestMethod]
        public void SendingMode_IsTheDefaultOneUnlessAskedFor()
        {
            AssertSendingMode(SendingMode.OneByOne, null, "");
            AssertSendingMode(SendingMode.OneByOne, ExampleConfiguration.Technical, "");
            AssertSendingMode(SendingMode.OneByOne, "{\"schemaVersion\":1}", "");
            AssertSendingMode(SendingMode.OneByOne, "{\"schemaVersion\":1,\"sendingMode\":\"oneByOne\"}", "");
            AssertSendingMode(SendingMode.SeveralAtOnce, "{\"schemaVersion\":1,\"sendingMode\":\"severalAtOnce\"}", "");
            AssertSendingMode(SendingMode.Group, "{\"schemaVersion\":1,\"sendingMode\":\"group\"}", "");
            AssertSendingMode(SendingMode.Unknown, "{\"schemaVersion\":1,\"sendingMode\":\"broadcast\"}", Describe("sendingMode", "broadcast", "oneByOne", "oneByOne, severalAtOnce ou group"));
            AssertSendingMode(SendingMode.Unknown, "{\"schemaVersion\":1,\"sendingMode\":4}", Describe("sendingMode", "4", "oneByOne", "oneByOne, severalAtOnce ou group"));
            AssertSendingMode(SendingMode.Unknown, "{\"schemaVersion\":1,\"sendingMode\":null}", Describe("sendingMode", "", "oneByOne", "oneByOne, severalAtOnce ou group"));
        }

        private static string Describe(string name, string shown, string used, string expected)
        {
            return "Attention : le paramétrage de " + name + " (« " + shown + " ») était inconnu, passage sur la valeur par défaut « "
                + used + " » pour la continuité de service. Attendu : " + expected + ".\n";
        }

        private static void AssertSendingMode(SendingMode expected, string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            TechnicalSettings settings = new JsonTechnicalSettingsRepository(new StubConfigurationSource(text), display).Get();

            Assert.IsTrue(settings.SendingMode == expected, text ?? "null");
            Assert.AreEqual(messages, display.AllMessages);
        }

        private static void AssertDebug(bool expected, string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            TechnicalSettings settings = new JsonTechnicalSettingsRepository(new StubConfigurationSource(text), display).Get();

            Assert.AreEqual(expected, settings.IsDebug, text ?? "null");
            Assert.AreEqual(messages, display.AllMessages);
        }

        private static void AssertMaxDevices(int expected, string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            TechnicalSettings settings = new JsonTechnicalSettingsRepository(new StubConfigurationSource(text), display).Get();

            Assert.AreEqual(expected, settings.MaxDevices, text ?? "null");
            Assert.AreEqual(messages, display.AllMessages);
        }
    }
}
