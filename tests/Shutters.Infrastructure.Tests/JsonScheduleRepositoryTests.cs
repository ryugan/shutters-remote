using System;
using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonScheduleRepositoryTests
    {
        private const string Valid = "\"name\":\"Morning\",\"scenario\":\"Open all\",\"at\":\"07:30\"";

        private static readonly Location Paris = new(48.8566, 2.3522);

        /// <summary>
        /// A schedule with only its required fields leaves every day at its exact time, and is active.
        /// </summary>
        [TestMethod]
        public void ShortestSchedule_LeavesEveryDay()
        {
            Schedule schedule = LoadOne(Valid);

            Assert.AreEqual("Morning", schedule.Name);
            Assert.AreEqual("Open all", schedule.ScenarioName);
            Assert.IsTrue(schedule.IsEnabled);
            Assert.AreEqual("mon tue wed thu fri sat sun ", GetDaysLeavingAt(schedule, "07:30"));
        }

        /// <summary>Each day name means its day, and a day written twice is there once.</summary>
        [TestMethod]
        public void Days_AreRead()
        {
            string[] names = ["mon", "tue", "wed", "thu", "fri", "sat", "sun"];

            foreach (string name in names)
            {
                Assert.AreEqual(name + " ", GetDaysLeavingAt(LoadOne(Valid + ",\"days\":[\"" + name + "\"]"), "07:30"));
            }

            Assert.AreEqual("sat sun ", GetDaysLeavingAt(LoadOne(Valid + ",\"days\":[\"sun\",\"sat\",\"sun\"]"), "07:30"));
        }

        /// <summary>The first and last minutes of the day are valid, and a disabled schedule is kept as such.</summary>
        [TestMethod]
        public void LimitsAndSwitch_AreRead()
        {
            const string Start = "\"name\":\"Test\",\"scenario\":\"Open all\",\"at\":";

            Assert.AreEqual("mon tue wed thu fri sat sun ", GetDaysLeavingAt(LoadOne(Start + "\"00:00\""), "00:00"));
            Assert.AreEqual("mon tue wed thu fri sat sun ", GetDaysLeavingAt(LoadOne(Start + "\"23:59\""), "23:59"));
            Assert.IsFalse(LoadOne(Valid + ",\"enabled\":false").IsEnabled);
            Assert.IsTrue(LoadOne(Valid + ",\"enabled\":true,\"random\":0").IsEnabled);
            Assert.IsTrue(LoadOne(Valid).Presence == SchedulePresence.Home);
            Assert.IsTrue(LoadOne(Valid + ",\"when\":\"home\"").Presence == SchedulePresence.Home);
            Assert.IsTrue(LoadOne(Valid + ",\"when\":\"away\"").Presence == SchedulePresence.Away);
            Assert.IsTrue(LoadOne(Valid + ",\"when\":\"always\"").Presence == SchedulePresence.Always);
            Assert.AreNotEqual(
                "mon tue wed thu fri sat sun ",
                GetDaysLeavingAt(LoadOne(Valid + ",\"random\":120"), "07:30"));
        }

        /// <summary>
        /// The delivered example loads without any message, with scenarios that exist. In January, the sunrise of the
        /// weekend is brought back to 09:00, and the last schedule waits for an empty house.
        /// </summary>
        [TestMethod]
        public void ExampleFile_IsValid()
        {
            ExampleHouse house = new();
            Schedule[] schedules = new JsonScheduleRepository(
                new StubConfigurationSource(ExampleConfiguration.Schedules),
                house.ScenarioRepository,
                new JsonSettingsRepository(new StubConfigurationSource(ExampleConfiguration.Settings), house.Display),
                house.Display).GetAll();

            Assert.AreEqual("", house.Display.AllMessages);
            Assert.AreEqual(4, schedules.Length);
            Assert.AreEqual("mon tue wed thu fri ", GetDaysLeavingAt(schedules[0], "07:30"));
            Assert.AreEqual("sat sun ", GetDaysLeavingAt(schedules[1], "09:00"));
            Assert.AreEqual("16:57", GetTime(schedules[2]));
            Assert.IsTrue(schedules[3].Presence == SchedulePresence.Away);
        }

        /// <summary>Each mistake refuses the schedule and says which one. Nothing is guessed: a shutter would move.</summary>
        [TestMethod]
        public void InvalidSchedule_IsRefusedWithItsReason()
        {
            const string Start = "\"name\":\"Test\",\"scenario\":\"Open all\"";
            const string BadRandom = "« random » invalide, nombre entier de 0 à 120 attendu";

            AssertIsRefused("\"scenario\":\"Open all\",\"at\":\"07:30\"", "nom absent ou vide");
            AssertIsRefused("\"name\":\"Test\",\"at\":\"07:30\"", "scénario inconnu «  »");
            AssertIsRefused("\"name\":\"Test\",\"scenario\":\"open all\",\"at\":\"07:30\"", "scénario inconnu « open all »");
            AssertTimeIsRefused(Start, "");
            AssertTimeIsRefused(Start, "7:30");
            AssertTimeIsRefused(Start, "24:00");
            AssertTimeIsRefused(Start, "07:60");
            AssertTimeIsRefused(Start, "07h30");
            AssertTimeIsRefused(Start, "-7:30");
            AssertTimeIsRefused(Start, "07:+5");
            AssertTimeIsRefused(Start, "07:30:00");
            AssertTimeIsRefused(Start, "Sunset");
            AssertIsRefused(Start, "heure invalide «  », attendu de 00:00 à 23:59, dawn, sunrise, sunset ou dusk");
            AssertIsRefused(Valid + ",\"days\":[]", "la liste « days » est absente ou vide");
            AssertIsRefused(Valid + ",\"days\":\"mon\"", "la liste « days » est absente ou vide");
            AssertIsRefused(Valid + ",\"days\":[\"mon\",\"lundi\"]", "jour inconnu « lundi », jours possibles : mon, tue, wed, thu, fri, sat, sun");
            AssertIsRefused(Valid + ",\"days\":[null]", "jour inconnu «  », jours possibles : mon, tue, wed, thu, fri, sat, sun");
            AssertIsRefused(Valid + ",\"random\":-1", BadRandom);
            AssertIsRefused(Valid + ",\"random\":121", BadRandom);
            AssertIsRefused(Valid + ",\"random\":\"15\"", BadRandom);
            AssertIsRefused(Valid + ",\"random\":1.5", BadRandom);
            AssertIsRefused(Valid + ",\"enabled\":\"false\"", "« enabled » invalide, true ou false attendu");
            AssertIsRefused(Valid + ",\"when\":\"Away\"", "« when » invalide « Away », valeurs possibles : home, away, always");
            AssertIsRefused(Valid + ",\"when\":null", "« when » invalide «  », valeurs possibles : home, away, always");
            AssertIsRefused(Valid + ",\"enabled\":null", "« enabled » invalide, true ou false attendu");
        }

        /// <summary>
        /// The four events of the sun in Paris on the 15th of January, then an offset on each side and both limits.
        /// </summary>
        [TestMethod]
        public void SunTimes_AreRead()
        {
            Assert.AreEqual("07:03", GetTime(LoadSun("\"dawn\"")));
            Assert.AreEqual("07:39", GetTime(LoadSun("\"sunrise\"")));
            Assert.AreEqual("16:21", GetTime(LoadSun("\"sunset\"")));
            Assert.AreEqual("16:57", GetTime(LoadSun("\"dusk\"")));
            Assert.AreEqual("16:01", GetTime(LoadSun("\"sunset\",\"offset\":-20")));
            Assert.AreEqual("16:41", GetTime(LoadSun("\"sunset\",\"offset\":20")));
            Assert.AreEqual("08:30", GetTime(LoadSun("\"sunrise\",\"notBefore\":\"08:30\"")));
            Assert.AreEqual("16:00", GetTime(LoadSun("\"dusk\",\"notBefore\":\"15:00\",\"notAfter\":\"16:00\"")));
        }

        /// <summary>
        /// Without the position of the house, or with fields that contradict each other, the schedule is refused.
        /// </summary>
        [TestMethod]
        public void InvalidSunTime_IsRefusedWithItsReason()
        {
            const string BadLimit = "« notBefore » ou « notAfter » invalide, attendu de 00:00 à 23:59";
            const string BadOffset = "« offset » invalide, nombre entier de -240 à 240 attendu";
            const string OnlyForTheSun = "« offset », « notBefore » et « notAfter » sont réservés aux heures du soleil";

            AssertIsRefused(
                "\"name\":\"Test\",\"scenario\":\"Open all\",\"at\":\"dusk\"",
                "« dusk » demande la position « location » dans settings.json");
            AssertIsRefused(Valid + ",\"offset\":5", OnlyForTheSun);
            AssertIsRefused(Valid + ",\"notBefore\":\"07:00\"", OnlyForTheSun);
            AssertSunIsRefused("\"dusk\",\"offset\":241", BadOffset);
            AssertSunIsRefused("\"dusk\",\"offset\":-241", BadOffset);
            AssertSunIsRefused("\"dusk\",\"offset\":\"5\"", BadOffset);
            AssertSunIsRefused("\"dusk\",\"notBefore\":\"7:00\"", BadLimit);
            AssertSunIsRefused("\"dusk\",\"notAfter\":null", BadLimit);
            AssertSunIsRefused("\"dusk\",\"notBefore\":\"22:00\",\"notAfter\":\"21:59\"", "« notBefore » est après « notAfter »");
        }

        /// <summary>A wrong entry does not take the others away, and two schedules with the same name are both refused.</summary>
        [TestMethod]
        public void OnlyTheWrongSchedules_AreRefused()
        {
            RecordingStatusDisplay display = new();

            Schedule[] schedules = Load(
                "{\"schemaVersion\":1,\"schedules\":[5,"
                + "{\"name\":\"Twin\",\"scenario\":\"Open all\",\"at\":\"08:00\"},"
                + "{\"name\":\"twin \",\"scenario\":\"Open all\",\"at\":\"09:00\"},"
                + "{" + Valid + "}]}",
                display).GetAll();

            Assert.AreEqual(1, schedules.Length);
            Assert.AreEqual("Morning", schedules[0].Name);
            Assert.AreEqual(
                "Programmation n° 1 refusée : ce n'est pas un objet JSON.\n"
                + "Programmation n° 2 refusée : nom en double.\n"
                + "Programmation n° 3 refusée : nom en double.\n",
                display.AllMessages);
        }

        /// <summary>No file is normal. An empty or damaged one is explained and never stops the device.</summary>
        [TestMethod]
        public void MissingOrUnreadableFile_LoadsNothing()
        {
            const string Prefix = "Programmations illisibles, aucune programmation chargée : ";

            AssertNothingIsLoaded(null, "");
            AssertNothingIsLoaded("", Prefix + "JSON invalide.\n");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"sche", Prefix + "JSON invalide.\n");
            AssertNothingIsLoaded("{\"schemaVersion\":1}", Prefix + "la liste « schedules » est absente.\n");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"schedules\":[]}", "");
        }

        private static Schedule LoadSun(string at)
        {
            return LoadOne("\"name\":\"Test\",\"scenario\":\"Open all\",\"at\":" + at, Paris);
        }

        private static void AssertSunIsRefused(string at, string reason)
        {
            RecordingStatusDisplay display = new();
            string text = "{\"schemaVersion\":1,\"schedules\":[{\"name\":\"Test\",\"scenario\":\"Open all\",\"at\":" + at + "}]}";

            Assert.AreEqual(0, Load(text, display, Paris).GetAll().Length, at);
            Assert.AreEqual("Programmation n° 1 refusée : " + reason + ".\n", display.AllMessages);
        }

        /// <summary>Time of the first departure of the 15th of January 2027, in UTC.</summary>
        private static string GetTime(Schedule schedule)
        {
            Assert.IsTrue(schedule.TryFindNext(TestTime.At("2027-01-15 00:00"), HouseTimeZone.Utc, out DateTime departure));
            return departure.ToString("HH:mm");
        }

        private static void AssertTimeIsRefused(string start, string time)
        {
            AssertIsRefused(start + ",\"at\":\"" + time + "\"", "heure invalide « " + time + " », attendu de 00:00 à 23:59, dawn, sunrise, sunset ou dusk");
        }

        private static void AssertIsRefused(string fields, string reason)
        {
            AssertNothingIsLoaded(
                "{\"schemaVersion\":1,\"schedules\":[{" + fields + "}]}",
                "Programmation n° 1 refusée : " + reason + ".\n");
        }

        private static void AssertNothingIsLoaded(string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            Assert.AreEqual(0, Load(text, display).GetAll().Length, text ?? "null");
            Assert.AreEqual(messages, display.AllMessages);
        }

        private static Schedule LoadOne(string fields, Location? location = null)
        {
            RecordingStatusDisplay display = new();
            Schedule[] schedules = Load("{\"schemaVersion\":1,\"schedules\":[{" + fields + "}]}", display, location).GetAll();

            Assert.AreEqual("", display.AllMessages);
            return schedules[0];
        }

        private static IScheduleRepository Load(string? text, IStatusDisplay display, Location? location = null)
        {
            Scenario scenario = new("Open all", [new(ScenarioActionType.Open, null, null, null)]);
            return new JsonScheduleRepository(new StubConfigurationSource(text), new StubScenarioRepository(scenario), new StubSettingsRepository(Language.English, location), display);
        }

        /// <summary>Looks at each day of a week, from Monday the 11th of January 2027.</summary>
        private static string GetDaysLeavingAt(Schedule schedule, string time)
        {
            string[] names = ["mon", "tue", "wed", "thu", "fri", "sat", "sun"];
            DateTime monday = TestTime.At("2027-01-11 " + time);
            string days = "";

            for (int i = 0; i < names.Length; i++)
            {
                DateTime departure = monday.AddDays(i);

                if (schedule.TryFindDeparture(departure.AddMinutes(-1), departure, HouseTimeZone.Utc, out _))
                {
                    days += names[i] + " ";
                }
            }

            return days;
        }
    }
}
