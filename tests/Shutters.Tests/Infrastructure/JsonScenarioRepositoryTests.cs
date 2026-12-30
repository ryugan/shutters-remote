using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonScenarioRepositoryTests
    {
        // Reads one action of each type. "*" means everyone, a group name gives its shutters, and a shutter
        // name gives that shutter. Position 0 is a real position, not a missing one.
        [TestMethod]
        public void ValidScenario_ResolvesEveryKindOfTarget()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            ScenarioAction[] actions = Load(
                "{\"name\":\"Test\",\"actions\":["
                + "{\"target\":\"*\",\"do\":\"open\"},"
                + "{\"target\":\"Upstairs\",\"do\":\"close\"},"
                + "{\"target\":\"Kitchen\",\"do\":\"goto\",\"position\":0},"
                + "{\"target\":\"Office\",\"do\":\"favorite\"}]}",
                display).FindByName("Test")!.Actions;

            Assert.AreEqual("", display.AllMessages);
            Assert.IsNull(actions[0].Targets);
            Assert.IsTrue(actions[0].Type == ScenarioActionType.Open);
            Assert.AreEqual(2, actions[1].Targets!.Length);
            Assert.IsTrue(actions[1].Type == ScenarioActionType.Close);
            Assert.AreEqual("Kitchen", actions[2].Targets![0].Name);
            Assert.AreEqual(0, actions[2].Position!.Percent);
            Assert.IsTrue(actions[3].Type == ScenarioActionType.GoToFavorite);
        }

        // Each mistake refuses the whole scenario, because half a scenario would surprise. The message says
        // which action and why, and the valid scenario next to it still loads.
        [TestMethod]
        public void InvalidScenario_IsRefusedWithItsReason_AndTheOthersAreLoaded()
        {
            AssertIsRefused("null", "ce n'est pas un objet JSON");
            AssertIsRefused("{\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"A\"}", "la liste « actions » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"actions\":[]}", "la liste « actions » est absente ou vide");
            AssertActionIsRefused("5", "ce n'est pas un objet JSON");
            AssertActionIsRefused("{\"do\":\"open\"}", "cible inconnue");
            AssertActionIsRefused("{\"target\":\"Garage\",\"do\":\"open\"}", "cible inconnue « Garage »");
            AssertActionIsRefused("{\"target\":\"*\"}", "action inconnue");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"dance\"}", "action inconnue « dance »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\"}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":101}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"open\",\"position\":10}", "position réservée à « goto »");
            AssertActionIsRefused("{\"target\":\"Kitchen\",\"do\":\"favorite\"}", "« Kitchen » n'a pas de position favorite");
        }

        // Two scenarios with the same name, whatever the case: nobody can tell which one was meant, so both
        // are refused.
        [TestMethod]
        public void DuplicatedNames_AreAllRefused()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();
            const string Actions = "\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}";

            IScenarioRepository scenarios = Load("{\"name\":\"Up\"," + Actions + ",{\"name\":\"up\"," + Actions, display);

            Assert.AreEqual(0, scenarios.GetAll().Length);
            Assert.AreEqual("Scénario n° 1 refusé : nom en double.\nScénario n° 2 refusé : nom en double.\n", display.AllMessages);
        }

        // Scenarios are optional: without the file, the device starts normally and says nothing.
        [TestMethod]
        public void MissingFile_MeansNoScenario()
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            Assert.AreEqual(0, LoadText(null, display).GetAll().Length);
            Assert.AreEqual("", display.AllMessages);
        }

        // A file that exists but cannot be used is a mistake: nothing is loaded and the reason is shown.
        [TestMethod]
        public void UnreadableText_LoadsNothingAndSaysIt()
        {
            AssertNothingIsLoaded("abc", "JSON invalide");
            AssertNothingIsLoaded("{\"scenarios\":[]}", "schemaVersion");
            AssertNothingIsLoaded("{\"schemaVersion\":1}", "la liste « scenarios » est absente");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"scenarios\":5}", "la liste « scenarios » est absente");
        }

        private static void AssertNothingIsLoaded(string text, string reason)
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            Assert.AreEqual(0, LoadText(text, display).GetAll().Length, text);
            Assert.AreEqual(1, display.Count, text);
            Assert.IsTrue(
                display.LastMessage.StartsWith("Scénarios illisibles, aucun scénario chargé : " + reason),
                display.LastMessage);
        }

        private static void AssertActionIsRefused(string action, string reason)
        {
            AssertIsRefused(
                "{\"name\":\"A\",\"actions\":[{\"target\":\"*\",\"do\":\"open\"}," + action + "]}",
                "action n° 2, " + reason);
        }

        private static void AssertIsRefused(string entry, string reason)
        {
            RecordingStatusDisplay display = new RecordingStatusDisplay();

            Scenario[] scenarios = Load(
                entry + ",{\"name\":\"Valid\",\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}",
                display).GetAll();

            Assert.AreEqual(1, scenarios.Length, entry);
            Assert.AreEqual("Valid", scenarios[0].Name);
            Assert.AreEqual(1, display.Count, entry);
            Assert.IsTrue(display.LastMessage.StartsWith("Scénario n° 1 refusé : " + reason), display.LastMessage);
        }

        private static IScenarioRepository Load(string entries, RecordingStatusDisplay display)
        {
            return LoadText("{\"schemaVersion\":1,\"scenarios\":[" + entries + "]}", display);
        }

        private static IScenarioRepository LoadText(string? text, RecordingStatusDisplay display)
        {
            Shutter bedroom = new Shutter(new ShutterId(1), "Bedroom");
            Shutter office = new Shutter(new ShutterId(2), "Office", "", new Position(40));
            IShutterRepository shutters = new InMemoryShutterRepository(
                new Shutter[] { bedroom, office, new Shutter(new ShutterId(3), "Kitchen") });
            ShutterGroup upstairs = new ShutterGroup("Upstairs", new Shutter[] { bedroom, office });

            return new JsonScenarioRepository(
                new StubConfigurationSource(text),
                shutters,
                new StubShutterGroupRepository(upstairs),
                display);
        }
    }
}
