using nanoFramework.TestFramework;
using Shutters.Application.Implementations;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Application
{
    [TestClass]
    public class NetworkCheckTests
    {
        private const string Searching = "Recherche des appareils du réseau Zigbee.\n";

        private static readonly DeviceId Bedroom = new(1);
        private static readonly DeviceId Lamp = new(2);
        private static readonly DeviceId Garage = new(3);
        private static readonly DeviceId Stranger = new(9);

        /// <summary>When everybody answers, one line says so and the network is left alone.</summary>
        [TestMethod]
        public void EveryDeviceAnswers_OneLineIsEnough()
        {
            StubDeviceNetwork network = new();
            RecordingStatusDisplay display = Watch(network);

            network.EndReading();

            Assert.AreEqual("Appareils qui répondent : 3 sur 3.\n", display.AllMessages);
            Assert.AreEqual(0, network.ScanCount);
            Assert.AreEqual("2 NetworkCheck", display.LastLevelAndSource);
        }

        /// <summary>
        /// The garage is silent and the network does not know it, but it knows a shutter that nobody configured: with
        /// both addresses on the screen, a copying mistake is easy to see.
        /// </summary>
        [TestMethod]
        public void SilentDeviceMissingFromTheNetwork_AsksForItsPowerAndItsAddress()
        {
            StubDeviceNetwork network = new()
            {
                Result = new ScanResult([new(Bedroom, "shutter"), new(Lamp, "light"), new(Stranger, "shutter")], true)
            };
            RecordingStatusDisplay display = Watch(network);

            network.EndReading(Garage);

            Assert.AreEqual(
                "Appareils qui répondent : 2 sur 3. Sans réponse : « Garage ».\n" + Searching
                + "Trouvé : 0x0000000000000001, volet, « Bedroom ».\n"
                + "Trouvé : 0x0000000000000002, lampe, « Lamp ».\n"
                + "Trouvé : 0x0000000000000009, volet, absent de devices.json.\n"
                + "Recherche terminée, appareils trouvés : 3.\n"
                + "« Garage » n'est pas sur le réseau. Vérifiez son courant, puis son adresse 0x0000000000000003 dans devices.json.\n",
                display.AllMessages);
        }

        /// <summary>A silent device that the network knows has the right address: the message must not blame it.</summary>
        [TestMethod]
        public void SilentDeviceKnownByTheNetwork_IsTooFarOrWithoutPower()
        {
            StubDeviceNetwork network = new() { Result = new ScanResult([new(Garage, "shutter")], true) };
            RecordingStatusDisplay display = Watch(network);

            network.EndReading(Garage);

            Assert.AreEqual(
                "« Garage » est connu du réseau mais ne répond pas : il est trop loin, ou son courant vient d'être coupé.",
                display.LastMessage);
        }

        /// <summary>When nobody answers, the cause is common: the list of names would hide it.</summary>
        [TestMethod]
        public void NobodyAnswers_PointsAtTheBoxAndTheNetwork()
        {
            StubDeviceNetwork network = new();
            RecordingStatusDisplay display = Watch(network);

            network.EndReading(Bedroom, Lamp, Garage);

            string first = display.AllMessages.Substring(0, display.AllMessages.IndexOf('\n'));
            Assert.AreEqual(
                "Appareils qui répondent : 0 sur 3. Vérifiez que le boîtier est dans le réseau de la maison et assez près des appareils, puis que le courant n'est pas coupé.",
                first);
        }

        /// <summary>A search cut short proves nothing about what it did not find, so no device is declared missing.</summary>
        [TestMethod]
        public void IncompleteSearch_DeclaresNobodyMissing()
        {
            StubDeviceNetwork network = new() { Result = new ScanResult([], false) };
            RecordingStatusDisplay display = Watch(network);

            network.EndReading(Garage);

            Assert.AreEqual("Recherche incomplète, appareils trouvés : 0. Il peut en manquer.", display.LastMessage);
            Assert.AreEqual("3 NetworkCheck", display.LastLevelAndSource);
        }

        /// <summary>The link comes back several times a day: only a change deserves new lines and a new search.</summary>
        [TestMethod]
        public void SameSummary_IsShownOnce()
        {
            StubDeviceNetwork network = new();
            RecordingStatusDisplay display = Watch(network);
            network.EndReading(Garage);
            int count = display.Count;

            network.EndReading(Garage);
            Assert.AreEqual(count, display.Count);

            network.EndReading();
            Assert.AreEqual("Appareils qui répondent : 3 sur 3.", display.LastMessage);
            Assert.AreEqual(1, network.ScanCount);
        }

        /// <summary>
        /// First installation: nothing is configured, and the box lists the addresses to copy. A type that this version
        /// does not drive is listed too.
        /// </summary>
        [TestMethod]
        public void NothingConfigured_ListsTheNetwork()
        {
            StubDeviceNetwork network = new() { Result = new ScanResult([new(Stranger, "other")], true) };
            RecordingStatusDisplay display = new();
            NetworkCheck check = new(new InMemoryDeviceRepository([]), network, display);

            network.EndReading();

            Assert.IsNotNull(check);
            Assert.AreEqual(
                "Aucun appareil dans devices.json.\n" + Searching
                + "Trouvé : 0x0000000000000009, autre appareil, non piloté, absent de devices.json.\n"
                + "Recherche terminée, appareils trouvés : 1.\n",
                display.AllMessages);
        }

        /// <summary>With a single device, its silence says nothing about the others: the message names it.</summary>
        [TestMethod]
        public void OnlyDeviceSilent_IsNamed()
        {
            StubDeviceNetwork network = new() { Result = new ScanResult([], false) };
            RecordingStatusDisplay display = new();
            _ = new NetworkCheck(new InMemoryDeviceRepository([new Shutter(Garage, "Garage")]), network, display);

            network.EndReading(Garage);

            string first = display.AllMessages.Substring(0, display.AllMessages.IndexOf('\n'));
            Assert.AreEqual("Appareils qui répondent : 0 sur 1. Sans réponse : « Garage ».", first);
        }

        /// <summary>An empty network is a normal answer. Every silent device is then missing, and each one is named.</summary>
        [TestMethod]
        public void EmptyNetwork_NamesEveryMissingDevice()
        {
            StubDeviceNetwork network = new();
            RecordingStatusDisplay display = Watch(network);

            network.EndReading(Lamp, Garage);

            Assert.IsTrue(display.AllMessages.IndexOf("Recherche terminée, appareils trouvés : 0.") > 0);
            Assert.IsTrue(display.AllMessages.IndexOf("« Lamp » n'est pas sur le réseau.") > 0);
            Assert.IsTrue(display.AllMessages.IndexOf("« Garage » n'est pas sur le réseau.") > 0);
        }

        /// <summary>
        /// Asked for while all is well, the list names the configured devices, and a device that it does not see is not
        /// declared missing: it answered.
        /// </summary>
        [TestMethod]
        public void ShowNetwork_OnDemand_OnlyLists()
        {
            StubDeviceNetwork network = new() { Result = new ScanResult([new(Lamp, "light")], true) };
            RecordingStatusDisplay display = new();
            NetworkCheck check = new(new InMemoryDeviceRepository([new Shutter(Bedroom, "Bedroom"), new Light(Lamp, "Lamp")]), network, display);

            check.ShowNetwork();

            Assert.AreEqual(
                Searching + "Trouvé : 0x0000000000000002, lampe, « Lamp ».\nRecherche terminée, appareils trouvés : 1.\n",
                display.AllMessages);
        }

        private static RecordingStatusDisplay Watch(StubDeviceNetwork network)
        {
            RecordingStatusDisplay display = new();
            _ = new NetworkCheck(
                new InMemoryDeviceRepository([new Shutter(Bedroom, "Bedroom"), new Light(Lamp, "Lamp"), new Shutter(Garage, "Garage")]),
                network,
                display);

            return display;
        }
    }
}
