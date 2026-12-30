using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonShutterGroupRepositoryTests
    {
        // A group written with shutter names gives the matching shutters, in the same order.
        [TestMethod]
        public void ValidGroup_IsLoadedWithItsShutters()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            ShutterGroup group = Load("{\"name\":\"Upstairs\",\"shutters\":[\"Bedroom\",\"Office\"]}", display)
                .FindByName("Upstairs")!;

            Assert.AreEqual(2, group.Shutters.Length);
            Assert.AreEqual("Office", group.Shutters[1].Name);
            Assert.AreEqual("", display.AllMessages);
        }

        // Each mistake refuses the group and says why, and the valid group next to it still loads. A group
        // cannot take the name of a shutter or "*", because a scenario could not tell them apart.
        [TestMethod]
        public void InvalidGroup_IsRefusedWithItsReason_AndTheOthersAreLoaded()
        {
            AssertIsRefused("5", "ce n'est pas un objet JSON");
            AssertIsRefused("{\"shutters\":[\"Bedroom\"]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"abcdefghijklmnopqrstuvwxyzabcdefg\",\"shutters\":[\"Bedroom\"]}", "nom trop long");
            AssertIsRefused("{\"name\":\"A\"}", "la liste « shutters » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"shutters\":[]}", "la liste « shutters » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"shutters\":[\"Garage\"]}", "volet inconnu « Garage »");
            AssertIsRefused("{\"name\":\"A\",\"shutters\":[5]}", "volet inconnu « 5 »");
            AssertIsRefused("{\"name\":\"A\",\"shutters\":[\"Office\",\"Office\"]}", "volet cité deux fois « Office »");
            AssertIsRefused("{\"name\":\"bedroom\",\"shutters\":[\"Office\"]}", "ce nom est déjà celui d'un volet");
            AssertIsRefused("{\"name\":\"*\",\"shutters\":[\"Office\"]}", "« * » est réservé");
        }

        // Two groups with the same name, whatever the case: nobody can tell which one was meant, so both are
        // refused.
        [TestMethod]
        public void DuplicatedNames_AreAllRefused()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            IShutterGroupRepository groups = Load(
                "{\"name\":\"Up\",\"shutters\":[\"Office\"]},{\"name\":\"up\",\"shutters\":[\"Bedroom\"]}",
                display);

            Assert.AreEqual(0, groups.GetAll().Length);
            Assert.AreEqual("Groupe n° 1 refusé : nom en double.\nGroupe n° 2 refusé : nom en double.\n", display.AllMessages);
        }

        // Groups are optional: a file without them is fine. An unreadable file is already reported by the
        // shutters, so nothing is repeated here. A list of the wrong type is reported.
        [TestMethod]
        public void MissingList_MeansNoGroup()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            Assert.AreEqual(0, LoadText("{\"schemaVersion\":1}", display).GetAll().Length);
            Assert.AreEqual(0, LoadText(null, display).GetAll().Length);
            Assert.AreEqual(0, LoadText("abc", display).GetAll().Length);
            Assert.AreEqual("", display.AllMessages);

            Assert.AreEqual(0, LoadText("{\"schemaVersion\":1,\"groups\":{}}", display).GetAll().Length);
            Assert.AreEqual("Groupes ignorés : « groups » n'est pas une liste.\n", display.AllMessages);
        }

        private static void AssertIsRefused(string entry, string reason)
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            IShutterGroupRepository groups = Load(entry + ",{\"name\":\"Valid\",\"shutters\":[\"Office\"]}", display);

            Assert.AreEqual(1, groups.GetAll().Length, entry);
            Assert.AreEqual("Valid", groups.GetAll()[0].Name);
            Assert.AreEqual(1, display.Count, entry);
            Assert.IsTrue(display.LastMessage.StartsWith("Groupe n° 1 refusé : " + reason), display.LastMessage);
        }

        private static IShutterGroupRepository Load(string entries, RecordingStatusDisplay display)
        {
            return LoadText("{\"schemaVersion\":1,\"groups\":[" + entries + "]}", display);
        }

        private static IShutterGroupRepository LoadText(string? text, RecordingStatusDisplay display)
        {
            IShutterRepository shutters = new InMemoryShutterRepository(new Shutter[]
            {
                new Shutter(new ShutterId(1), "Bedroom"),
                new Shutter(new ShutterId(2), "Office"),
            });

            return new JsonShutterGroupRepository(new StubConfigurationSource(text), shutters, display);
        }
    }
}
