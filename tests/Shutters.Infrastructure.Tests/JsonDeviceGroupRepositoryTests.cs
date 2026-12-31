using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonDeviceGroupRepositoryTests
    {
        /// <summary>A group written with shutter names gives the matching shutters, in the same order.</summary>
        [TestMethod]
        public void ValidGroup_IsLoadedWithItsDevices()
        {
            RecordingStatusDisplay display = new();

            DeviceGroup group = Load("{\"name\":\"Upstairs\",\"devices\":[\"Bedroom\",\"Office\"]}", display)
                .FindByName("Upstairs")!;

            Assert.AreEqual(2, group.Devices.Length);
            Assert.AreEqual("Office", group.Devices[1].Name);
            Assert.AreEqual("", display.AllMessages);
        }

        /// <summary>
        /// Each mistake refuses the group and says why, and the valid group next to it still loads. A group cannot take
        /// the name of a shutter or "*", because a scenario could not tell them apart.
        /// </summary>
        [TestMethod]
        public void InvalidGroup_IsRefusedWithItsReason_AndTheOthersAreLoaded()
        {
            AssertIsRefused("5", "ce n'est pas un objet JSON");
            AssertIsRefused("{\"devices\":[\"Bedroom\"]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"abcdefghijklmnopqrstuvwxyzabcdefg\",\"devices\":[\"Bedroom\"]}", "nom trop long");
            AssertIsRefused("null", "ce n'est pas un objet JSON");
            AssertIsRefused("{}", "nom absent ou vide");
            AssertIsRefused("{\"name\":null,\"devices\":[\"Bedroom\"]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"\",\"devices\":[\"Bedroom\"]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":5,\"devices\":[\"Bedroom\"]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"A\",\"devices\":null}", "la liste « devices » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"devices\":\"Bedroom\"}", "la liste « devices » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[null]}", "appareil inconnu «  »");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[\"\"]}", "appareil inconnu «  »");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[\"bedroom\"]}", "appareil inconnu « bedroom »");
            AssertIsRefused("{\"name\":\"A\"}", "la liste « devices » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[]}", "la liste « devices » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[\"Garage\"]}", "appareil inconnu « Garage »");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[5]}", "appareil inconnu « 5 »");
            AssertIsRefused("{\"name\":\"A\",\"devices\":[\"Office\",\"Office\"]}", "appareil cité deux fois « Office »");
            AssertIsRefused("{\"name\":\"bedroom\",\"devices\":[\"Office\"]}", "ce nom est déjà celui d'un appareil");
            AssertIsRefused("{\"name\":\"*\",\"devices\":[\"Office\"]}", "« * » est réservé");
        }

        /// <summary>
        /// Two groups with the same name, whatever the case: nobody can tell which one was meant, so both are refused.
        /// </summary>
        [TestMethod]
        public void DuplicatedNames_AreAllRefused()
        {
            RecordingStatusDisplay display = new();

            IDeviceGroupRepository groups = Load(
                "{\"name\":\"Up\",\"devices\":[\"Office\"]},{\"name\":\"up\",\"devices\":[\"Bedroom\"]}",
                display);

            Assert.AreEqual(0, groups.GetAll().Length);
            Assert.AreEqual("Groupe n° 1 refusé : nom en double.\nGroupe n° 2 refusé : nom en double.\n", display.AllMessages);
        }

        /// <summary>Groups are optional: without the file, the device starts normally and says nothing.</summary>
        [TestMethod]
        public void MissingFile_MeansNoGroup()
        {
            RecordingStatusDisplay display = new();

            Assert.AreEqual(0, LoadText(null, display).GetAll().Length);
            Assert.AreEqual("", display.AllMessages);
        }

        /// <summary>
        /// A file that exists but cannot be used is a mistake: nothing is loaded and the reason is shown.
        /// </summary>
        [TestMethod]
        public void UnreadableText_LoadsNothingAndSaysIt()
        {
            AssertNothingIsLoaded("", "JSON invalide");
            AssertNothingIsLoaded("   ", "JSON invalide");
            AssertNothingIsLoaded("null", "JSON invalide");
            AssertNothingIsLoaded("abc", "JSON invalide");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"groups\":null}", "la liste « groups » est absente");
            AssertNothingIsLoaded("{\"groups\":[]}", "schemaVersion");
            AssertNothingIsLoaded("{\"schemaVersion\":1}", "la liste « groups » est absente");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"groups\":5}", "la liste « groups » est absente");
        }

        /// <summary>
        /// Cuts a valid file at every possible length, as an interrupted copy would. The empty file is the first case.
        /// Each time, the device reports it and carries on.
        /// </summary>
        [TestMethod]
        public void TruncatedText_NeverCrashes()
        {
            string text = "{\"schemaVersion\":1,\"groups\":[{\"name\":\"Up\",\"devices\":[\"Office\"]}]}";

            for (int length = 0; length < text.Length; length++)
            {
                AssertNothingIsLoaded(text.Substring(0, length), "JSON invalide");
            }
        }

        /// <summary>
        /// A group that names an ignored shutter, one too many or of an unknown type, still moves the others. It is
        /// refused only when none is left.
        /// </summary>
        [TestMethod]
        public void IgnoredDevice_IsSkippedAndTheGroupIsKept()
        {
            RecordingStatusDisplay display = new();
            IDeviceRepository devices = new LimitedDeviceRepository("Garage", new Shutter(new DeviceId(2), "Office"));

            IDeviceGroupRepository groups = new JsonDeviceGroupRepository(
                new StubConfigurationSource("{\"schemaVersion\":1,\"groups\":["
                    + "{\"name\":\"Mixed\",\"devices\":[\"Garage\",\"Office\"]},{\"name\":\"Empty\",\"devices\":[\"Garage\"]}]}"),
                devices,
                display);

            Assert.AreEqual(1, groups.GetAll().Length);
            Assert.AreEqual(1, groups.FindByName("Mixed")!.Devices.Length);
            Assert.AreEqual("Office", groups.FindByName("Mixed")!.Devices[0].Name);
            Assert.AreEqual("Groupe n° 2 refusé : aucun de ses appareils n'est utilisable.\n", display.AllMessages);
        }

        private static void AssertNothingIsLoaded(string text, string reason)
        {
            RecordingStatusDisplay display = new();

            Assert.AreEqual(0, LoadText(text, display).GetAll().Length, text);
            Assert.AreEqual(1, display.Count, text);
            Assert.IsTrue(
                display.LastMessage.StartsWith("Groupes illisibles, aucun groupe chargé : " + reason),
                display.LastMessage);
        }

        private static void AssertIsRefused(string entry, string reason)
        {
            RecordingStatusDisplay display = new();

            IDeviceGroupRepository groups = Load(entry + ",{\"name\":\"Valid\",\"devices\":[\"Office\"]}", display);

            Assert.AreEqual(1, groups.GetAll().Length, entry);
            Assert.AreEqual("Valid", groups.GetAll()[0].Name);
            Assert.AreEqual(1, display.Count, entry);
            Assert.IsTrue(display.LastMessage.StartsWith("Groupe n° 1 refusé : " + reason), display.LastMessage);
        }

        private static IDeviceGroupRepository Load(string entries, RecordingStatusDisplay display)
        {
            return LoadText("{\"schemaVersion\":1,\"groups\":[" + entries + "]}", display);
        }

        private static IDeviceGroupRepository LoadText(string? text, RecordingStatusDisplay display)
        {
            IDeviceRepository devices = new InMemoryDeviceRepository(
            [
                new Shutter(new DeviceId(1), "Bedroom"),
                new Shutter(new DeviceId(2), "Office"),
            ]);

            return new JsonDeviceGroupRepository(new StubConfigurationSource(text), devices, display);
        }
    }
}
