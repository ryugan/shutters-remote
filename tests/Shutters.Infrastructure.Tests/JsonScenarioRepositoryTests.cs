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
        /// <summary>
        /// Reads one action of each type. "*" means everyone, a group name gives its shutters, and a shutter name gives
        /// that shutter. Position 0 is a real position, not a missing one.
        /// </summary>
        [TestMethod]
        public void ValidScenario_ResolvesEveryKindOfTarget()
        {
            RecordingStatusDisplay display = new();

            ScenarioAction[] actions = Load(
                "{\"name\":\"Test\",\"actions\":["
                + "{\"target\":\"*\",\"do\":\"open\"},"
                + "{\"target\":\"Upstairs\",\"do\":\"close\"},"
                + "{\"target\":\"Kitchen\",\"do\":\"goto\",\"position\":0},"
                + "{\"target\":\"Office\",\"do\":\"favorite\"},"
                + "{\"target\":\"*\",\"do\":\"raise\",\"by\":1},"
                + "{\"target\":\"*\",\"do\":\"lower\",\"by\":100}]}",
                display).FindByName("Test")!.Actions;

            Assert.AreEqual("", display.AllMessages);
            Assert.IsNull(actions[0].Targets);
            Assert.IsTrue(actions[0].Type == ScenarioActionType.Open);
            Assert.AreEqual(2, actions[1].Targets!.Length);
            Assert.IsTrue(actions[1].Type == ScenarioActionType.Close);
            Assert.AreEqual("Kitchen", actions[2].Targets![0].Name);
            Assert.AreEqual(0, actions[2].Position!.Percent);
            Assert.IsTrue(actions[3].Type == ScenarioActionType.GoToFavorite);
            Assert.IsTrue(actions[4].Type == ScenarioActionType.Raise);
            Assert.AreEqual(1, actions[4].Step!.Percent);
            Assert.IsTrue(actions[5].Type == ScenarioActionType.Lower);
            Assert.AreEqual(100, actions[5].Step!.Percent);
        }

        /// <summary>
        /// "The bedroom and the kitchen": a list mixes shutters and groups. A shutter named twice, by itself and
        /// through its group, is there once.
        /// </summary>
        [TestMethod]
        public void ListOfTargets_MixesDevicesAndGroups()
        {
            Assert.AreEqual("Bedroom, Kitchen, ", LoadTargets("\"target\":[\"Bedroom\",\"Kitchen\"]"));
            Assert.AreEqual("Bedroom, Office, Kitchen, ", LoadTargets("\"target\":[\"Bedroom\",\"Upstairs\",\"Kitchen\"]"));
            Assert.AreEqual("Kitchen, ", LoadTargets("\"target\":[\"Kitchen\"]"));
            Assert.AreEqual("Bedroom, Office, Kitchen, ", LoadTargets("\"target\":[\"Kitchen\",\"*\"]"));
        }

        /// <summary>
        /// "Everything but the bedroom": the exception is a shutter, a group or a list, and applies to any target. An
        /// exception that removes nothing is not a mistake: the group may change later.
        /// </summary>
        [TestMethod]
        public void Except_RemovesDevices()
        {
            Assert.AreEqual("Office, Kitchen, ", LoadTargets("\"target\":\"*\",\"except\":\"Bedroom\""));
            Assert.AreEqual("Kitchen, ", LoadTargets("\"target\":\"*\",\"except\":\"Upstairs\""));
            Assert.AreEqual("Office, ", LoadTargets("\"target\":\"*\",\"except\":[\"Bedroom\",\"Kitchen\"]"));
            Assert.AreEqual("Office, ", LoadTargets("\"target\":\"Upstairs\",\"except\":\"Bedroom\""));
            Assert.AreEqual("Bedroom, Office, ", LoadTargets("\"target\":\"Upstairs\",\"except\":\"Kitchen\""));
        }

        /// <summary>
        /// "Everyone but the bedroom to their favorite position" skips the shutters without a favorite, exactly as "*"
        /// does. Naming such a shutter stays a mistake, in a list too.
        /// </summary>
        [TestMethod]
        public void FavoriteWithAnException_SkipsThoseWithoutOne()
        {
            RecordingStatusDisplay display = new();
            IScenarioRepository scenarios = Load(
                "{\"name\":\"Test\",\"actions\":[{\"target\":\"*\",\"except\":\"Bedroom\",\"do\":\"favorite\"}]}",
                display);

            Assert.AreEqual("", display.AllMessages);
            Assert.AreEqual(1, scenarios.GetAll().Length);
            AssertActionIsRefused(
                "{\"target\":[\"Office\",\"Kitchen\"],\"do\":\"favorite\"}",
                "« Kitchen » n'a pas de position favorite");
        }

        /// <summary>
        /// Each mistake in a list or an exception refuses the scenario and names the wrong part. An exception that
        /// leaves nobody would be a scenario that does nothing.
        /// </summary>
        [TestMethod]
        public void InvalidListOrException_IsRefusedWithItsReason()
        {
            AssertActionIsRefused("{\"target\":[],\"do\":\"open\"}", "la liste « target » est vide");
            AssertActionIsRefused("{\"target\":[\"Bedroom\",\"Garage\"],\"do\":\"open\"}", "cible inconnue « Garage »");
            AssertActionIsRefused("{\"target\":[\"Bedroom\",null],\"do\":\"open\"}", "cible inconnue «  »");
            AssertActionIsRefused("{\"target\":[\"Bedroom\",5],\"do\":\"open\"}", "cible inconnue « 5 »");
            AssertActionIsRefused("{\"target\":{},\"do\":\"open\"}", "cible inconnue");
            AssertActionIsRefused("{\"target\":\"*\",\"except\":\"Garage\",\"do\":\"open\"}", "exception inconnue « Garage »");
            AssertActionIsRefused("{\"target\":\"*\",\"except\":\"\",\"do\":\"open\"}", "exception inconnue «  »");
            AssertActionIsRefused("{\"target\":\"*\",\"except\":null,\"do\":\"open\"}", "exception inconnue «  »");
            AssertActionIsRefused("{\"target\":\"*\",\"except\":[],\"do\":\"open\"}", "la liste « except » est vide");
            AssertActionIsRefused("{\"target\":\"*\",\"except\":\"*\",\"do\":\"open\"}", "l'exception ne laisse aucun appareil");
            AssertActionIsRefused("{\"target\":\"Bedroom\",\"except\":\"Upstairs\",\"do\":\"open\"}", "l'exception ne laisse aucun appareil");
        }

        /// <summary>
        /// Each mistake refuses the whole scenario, because half a scenario would surprise. The message says which
        /// action and why, and the valid scenario next to it still loads.
        /// </summary>
        [TestMethod]
        public void InvalidScenario_IsRefusedWithItsReason_AndTheOthersAreLoaded()
        {
            AssertIsRefused("null", "ce n'est pas un objet JSON");
            AssertIsRefused("{\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":null,\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"  \",\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}", "nom absent ou vide");
            AssertIsRefused("{\"name\":\"A\",\"actions\":null}", "la liste « actions » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\"}", "la liste « actions » est absente ou vide");
            AssertIsRefused("{\"name\":\"A\",\"actions\":[]}", "la liste « actions » est absente ou vide");
            AssertActionIsRefused("5", "ce n'est pas un objet JSON");
            AssertActionIsRefused("{\"do\":\"open\"}", "cible inconnue");
            AssertActionIsRefused("{\"target\":\"Garage\",\"do\":\"open\"}", "cible inconnue « Garage »");
            AssertActionIsRefused("{\"target\":\"*\"}", "action inconnue");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"dance\"}", "action inconnue « dance »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\"}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":30.5}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":1e2}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":null}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":\"\"}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":\"30\"}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":true}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":[30]}", "position absente ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"raise\"}", "« by » absent ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"lower\",\"by\":0}", "« by » absent ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"raise\",\"by\":-10}", "« by » absent ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"lower\",\"by\":10.5}", "« by » absent ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"lower\",\"by\":null}", "« by » absent ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"raise\",\"by\":\"10\"}", "« by » absent ou invalide");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"raise\",\"by\":10,\"position\":10}", "position réservée à « goto »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"goto\",\"position\":10,\"by\":10}", "« by » réservé à « raise » et « lower »");
            AssertActionIsRefused("null", "ce n'est pas un objet JSON");
            AssertActionIsRefused("{}", "cible inconnue «  »");
            AssertActionIsRefused("{\"target\":null,\"do\":\"open\"}", "cible inconnue «  »");
            AssertActionIsRefused("{\"target\":\"\",\"do\":\"open\"}", "cible inconnue «  »");
            AssertActionIsRefused("{\"target\":5,\"do\":\"open\"}", "cible inconnue « 5 »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":null}", "action inconnue «  »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"\"}", "action inconnue «  »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"Open\"}", "action inconnue « Open »");
            AssertActionIsRefused("{\"target\":\"*\",\"do\":\"open\",\"position\":10}", "position réservée à « goto »");
            AssertActionIsRefused("{\"target\":\"Kitchen\",\"do\":\"favorite\"}", "« Kitchen » n'a pas de position favorite");
        }

        /// <summary>
        /// A number beyond the limits stops at the limit, even when it does not fit in 32 bits. Going below 0 closes,
        /// going above 100 opens, and a step above 100 is a full travel.
        /// </summary>
        [TestMethod]
        public void NumberBeyondTheLimits_StopsAtTheLimit()
        {
            RecordingStatusDisplay display = new();

            ScenarioAction[] actions = Load(
                "{\"name\":\"Test\",\"actions\":["
                + "{\"target\":\"*\",\"do\":\"goto\",\"position\":-10},"
                + "{\"target\":\"*\",\"do\":\"goto\",\"position\":200},"
                + "{\"target\":\"*\",\"do\":\"goto\",\"position\":-2147483649},"
                + "{\"target\":\"*\",\"do\":\"goto\",\"position\":2147483648},"
                + "{\"target\":\"*\",\"do\":\"raise\",\"by\":200},"
                + "{\"target\":\"*\",\"do\":\"lower\",\"by\":99999999999}]}",
                display).FindByName("Test")!.Actions;

            Assert.AreEqual("", display.AllMessages);
            Assert.AreEqual(0, actions[0].Position!.Percent);
            Assert.AreEqual(100, actions[1].Position!.Percent);
            Assert.AreEqual(0, actions[2].Position!.Percent);
            Assert.AreEqual(100, actions[3].Position!.Percent);
            Assert.AreEqual(100, actions[4].Step!.Percent);
            Assert.AreEqual(100, actions[5].Step!.Percent);
        }

        /// <summary>
        /// Two scenarios with the same name, whatever the case: nobody can tell which one was meant, so both are
        /// refused.
        /// </summary>
        [TestMethod]
        public void DuplicatedNames_AreAllRefused()
        {
            RecordingStatusDisplay display = new();
            const string Actions = "\"actions\":[{\"target\":\"*\",\"do\":\"open\"}]}";

            IScenarioRepository scenarios = Load("{\"name\":\"Up\"," + Actions + ",{\"name\":\"up\"," + Actions, display);

            Assert.AreEqual(0, scenarios.GetAll().Length);
            Assert.AreEqual("Scénario n° 1 refusé : nom en double.\nScénario n° 2 refusé : nom en double.\n", display.AllMessages);
        }

        /// <summary>Scenarios are optional: without the file, the device starts normally and says nothing.</summary>
        [TestMethod]
        public void MissingFile_MeansNoScenario()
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
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"scenarios\":null}", "la liste « scenarios » est absente");
            AssertNothingIsLoaded("{\"scenarios\":[]}", "schemaVersion");
            AssertNothingIsLoaded("{\"schemaVersion\":1}", "la liste « scenarios » est absente");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"scenarios\":5}", "la liste « scenarios » est absente");
        }

        /// <summary>
        /// Cuts a valid file at every possible length, as an interrupted copy would. The empty file is the first case.
        /// Each time, the device reports it and carries on.
        /// </summary>
        [TestMethod]
        public void TruncatedText_NeverCrashes()
        {
            string text = "{\"schemaVersion\":1,\"scenarios\":[{\"name\":\"Up\",\"actions\":[{\"target\":\"*\",\"do\":\"goto\",\"position\":30}]}]}";

            for (int length = 0; length < text.Length; length++)
            {
                AssertNothingIsLoaded(text.Substring(0, length), "JSON invalide");
            }
        }

        /// <summary>
        /// Limit of nanoFramework.Json, listed in docs/WORKAROUNDS.md: it cannot read a number beyond 64 bits, so the
        /// whole file is refused and not only the wrong entry. No order leaves and nothing crashes. The script on the PC
        /// names the entry before sending. A failure after an update means that the limit is gone.
        /// </summary>
        [TestMethod]
        public void NumberTooBigForTheLibrary_RefusesTheWholeFile()
        {
            AssertNothingIsLoaded(
                "{\"schemaVersion\":1,\"scenarios\":[{\"name\":\"A\",\"actions\":[{\"target\":\"*\",\"do\":\"goto\",\"position\":99999999999999999999}]}]}",
                "JSON invalide");
        }

        /// <summary>Names of the shutters that an action with these targets concerns.</summary>
        private static string LoadTargets(string fields)
        {
            RecordingStatusDisplay display = new();
            Scenario? scenario = Load("{\"name\":\"Test\",\"actions\":[{" + fields + ",\"do\":\"open\"}]}", display).FindByName("Test");
            Assert.AreEqual("", display.AllMessages);
            string names = "";

            foreach (Device device in scenario!.Actions[0].Targets!)
            {
                names += device.Name + ", ";
            }

            return names;
        }

        /// <summary>
        /// Limit of nanoFramework.Json, listed in docs/WORKAROUNDS.md: it cannot read a list inside a list either. The
        /// whole file is refused, without any crash. A failure after an update means that the limit is gone.
        /// </summary>
        [TestMethod]
        public void ListInsideAList_RefusesTheWholeFile()
        {
            AssertNothingIsLoaded(
                "{\"schemaVersion\":1,\"scenarios\":[{\"name\":\"A\",\"actions\":[{\"target\":[[\"Bedroom\"]],\"do\":\"open\"}]}]}",
                "JSON invalide");
        }

        private static void AssertNothingIsLoaded(string text, string reason)
        {
            RecordingStatusDisplay display = new();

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

        /// <summary>
        /// A scenario that names an ignored shutter still moves the others, and an exception for such a
        /// shutter changes nothing. An action with nobody left is refused.
        /// </summary>
        [TestMethod]
        public void IgnoredDevice_IsSkippedAndTheScenarioIsKept()
        {
            RecordingStatusDisplay display = new();
            Shutter office = new(new DeviceId(2), "Office");

            Scenario[] scenarios = new JsonScenarioRepository(
                new StubConfigurationSource("{\"schemaVersion\":1,\"scenarios\":["
                    + "{\"name\":\"List\",\"actions\":[{\"target\":[\"Garage\",\"Office\"],\"do\":\"open\"}]},"
                    + "{\"name\":\"Except\",\"actions\":[{\"target\":\"*\",\"except\":\"Garage\",\"do\":\"open\"}]},"
                    + "{\"name\":\"Alone\",\"actions\":[{\"target\":\"Garage\",\"do\":\"open\"}]}]}"),
                new LimitedDeviceRepository("Garage", office),
                new StubDeviceGroupRepository(new DeviceGroup("Upstairs", [office])),
                display).GetAll();

            Assert.AreEqual(2, scenarios.Length);
            Assert.AreEqual(1, scenarios[0].Actions[0].Targets!.Length);
            Assert.AreEqual(1, scenarios[1].Actions[0].Targets!.Length);
            Assert.AreEqual("Scénario n° 3 refusé : action n° 1, aucun appareil à piloter.\n", display.AllMessages);
        }

        private static void AssertIsRefused(string entry, string reason)
        {
            RecordingStatusDisplay display = new();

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
            Shutter bedroom = new(new DeviceId(1), "Bedroom");
            Shutter office = new(new DeviceId(2), "Office", "", new Position(40));
            IDeviceRepository devices = new InMemoryDeviceRepository(
                [bedroom, office, new Shutter(new DeviceId(3), "Kitchen")]);
            DeviceGroup upstairs = new("Upstairs", [bedroom, office]);

            return new JsonScenarioRepository(
                new StubConfigurationSource(text),
                devices,
                new StubDeviceGroupRepository(upstairs),
                display);
        }
    }
}
