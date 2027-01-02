using System;
using System.IO;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Dto;
using Shutters.Box;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Integration
{
    /// <summary>
    /// Whole chains, from the files on the disk to the bytes received by the module and the sentence for the user.
    /// Few on purpose: the details of each part are covered by its own unit tests.
    /// </summary>
    [TestClass]
    public class ApplicationChainTests
    {
        private const string FrenchSettings = "{\"schemaVersion\":1,\"language\":\"fr\"}";

        private static readonly DeviceId Bedroom = new(0x00124B0000000001);

        /// <summary>
        /// "Good night": the scenario of the file reaches every shutter, then the module reports the end of the move
        /// and the application knows that the bedroom is closed.
        /// </summary>
        [TestMethod]
        public void Scenario_GoesFromTheFileToTheModuleAndBack()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = Install(module, null))
            {
                GroupCommandResultDto result = box.Scenarios.Run("Good night");

                Assert.IsTrue(result.IsComplete);
                Assert.AreEqual("CLOSE 1, CLOSE 2, CLOSE 3, ", module.Orders);
                Assert.AreEqual("", box.Messages.DescribeResult(result));

                module.Send("STATE 00124B0000000001 0 S");
                WaitUntil(() => box.Devices.GetKnownState(Bedroom).Position.Percent == 0);
            }
        }

        /// <summary>
        /// "Raise upstairs by 20 %": the position comes from the module, the sum is made here, and only the two
        /// shutters of the group receive an order.
        /// </summary>
        [TestMethod]
        public void RelativeMove_ReadsThePositionThenSendsTheNewOne()
        {
            FakeZigbeeModule module = new() { Value = "50 S" };

            using (InstalledBox box = Install(module, null))
            {
                Assert.IsTrue(box.Groups.Raise("Upstairs", new MoveStep(20)).IsComplete);
                Assert.AreEqual("GOTO 1 70, GOTO 2 70, ", module.Orders);
            }
        }

        /// <summary>
        /// During "Good night", a toy stops the bedroom at 40 % and another shutter never starts. The module only sends
        /// positions, and the box itself shows what is wrong with each, in the language of the settings file.
        /// </summary>
        [TestMethod]
        public void BlockedShutter_IsExplainedByTheBox()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = Install(module, FrenchSettings))
            {
                Assert.IsTrue(box.Scenarios.Run("Good night").IsComplete);
                module.Send("STATE 00124B0000000001 70 C");
                module.Send("STATE 00124B0000000001 40 S");

                WaitUntil(() => box.Display.LastMessage ==
                    "Bedroom est à 40 % au lieu de 0 %. Si personne n'a arrêté ce volet, cherchez un obstacle sur son passage.");

                module.Send("STATE 00124B0000000002 100 S");
                WaitUntil(() => box.Display.LastMessage.IndexOf("n'a pas bougé et reste à 100 % au lieu de 0 %") > 0);
            }
        }

        /// <summary>
        /// The bedroom loses its power just after accepting "Good night". The module has nothing to say about it, so the
        /// box asks by itself, and explains that this shutter does not answer.
        /// </summary>
        [TestMethod]
        public void DeviceSilentAfterAnOrder_IsAskedAndExplained()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = Install(module, FrenchSettings, new MoveWatchOptions(TimeSpan.FromSeconds(1), 100)))
            {
                Assert.IsTrue(box.Scenarios.Run("Good night").IsComplete);
                module.Send("STATE 00124B0000000002 0 S");
                module.Send("STATE 00124B0000000003 0 S");
                module.Error = "UNREACH";

                WaitUntil(() => box.Display.LastMessage == "Bedroom ne répond pas. Vérifiez son alimentation, puis réessayez.");
                Assert.AreEqual(4, module.ReadCount);
            }
        }

        /// <summary>
        /// The delivered schedules, on a Friday in January. At 07:30 in Paris, which is 06:30 for the device, the
        /// module receives the orders of "Good morning" once. The others send nothing, and the
        /// next one follows the sun: the dusk of this day, at 17:57.
        /// </summary>
        [TestMethod]
        public void Schedule_ReachesTheModuleAtTheTimeOfTheHouse()
        {
            FakeZigbeeModule module = new();
            FakeClock clock = new();
            clock.Set("2027-01-15 06:29");

            using (InstalledBox box = Install(module, ExampleConfiguration.Settings, null, ExampleConfiguration.Schedules, clock))
            {
                Thread.Sleep(100);
                Assert.AreEqual("", module.Orders);

                clock.Set("2027-01-15 06:30");
                WaitUntil(() => module.Orders == "OPEN 1, OPEN 2, OPEN 3, ");
                WaitUntil(() => box.Display.LastMessage == "Prochaine programmation : « Evening », le 15/01/2027 à 17:57.");
                Thread.Sleep(100);
                Assert.AreEqual("OPEN 1, OPEN 2, OPEN 3, ", module.Orders);
            }
        }

        /// <summary>
        /// The power is cut after "suspend", at 07:29. The box starts again and is still suspended: the shutters stay
        /// closed at 07:30. Once it is active again, the next day works.
        /// </summary>
        [TestMethod]
        public void SuspendedSchedules_StaySuspendedAfterAPowerCut()
        {
            FakeZigbeeModule module = new();
            FakeClock clock = new();
            clock.Set("2027-01-14 06:29");

            using (InstalledBox box = Install(module, ExampleConfiguration.Settings, null, ExampleConfiguration.Schedules, clock))
            {
                box.Schedules.SetSuspended(true);
                box.KeepsItsState = true;
            }

            module = new FakeZigbeeModule();

            using (InstalledBox box = Install(module, ExampleConfiguration.Settings, null, ExampleConfiguration.Schedules, clock))
            {
                clock.Set("2027-01-14 06:30");
                Thread.Sleep(100);
                Assert.AreEqual("", module.Orders);

                box.Schedules.SetSuspended(false);
                clock.Set("2027-01-15 06:29");
                Thread.Sleep(100);
                clock.Set("2027-01-15 06:30");
                WaitUntil(() => module.Orders == "OPEN 1, OPEN 2, OPEN 3, ");
            }
        }

        /// <summary>
        /// The radio is stuck: the module answers but reaches nobody. The user hears one sentence, in the language of
        /// the settings file, that says to unplug the box.
        /// </summary>
        [TestMethod]
        public void StuckRadio_IsExplainedInTheLanguageOfTheSettings()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = Install(module, FrenchSettings))
            {
                module.Error = "UNREACH";

                Assert.AreEqual(
                    "Aucun appareil ne répond. Débranchez puis rebranchez le boîtier. "
                    + "Si rien ne change, vérifiez l'alimentation des appareils.",
                    box.Messages.DescribeResult(box.Scenarios.Run("Good night")));
            }
        }

        /// <summary>
        /// The module stops, then comes back. The failure is explained, and the same scenario works again without
        /// restarting the application.
        /// </summary>
        [TestMethod]
        public void ModuleLostThenBack_IsExplainedThenWorksAgain()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = Install(module, FrenchSettings))
            {
                module.IsMute = true;
                Assert.AreEqual(
                    "Le module Zigbee du boîtier ne répond pas. Redémarrez le boîtier.",
                    box.Messages.DescribeResult(box.Scenarios.Run("Good night")));

                int readCount = module.ReadCount;
                module.IsMute = false;
                WaitUntil(() => module.ReadCount == readCount + 3);
                Assert.IsTrue(box.Scenarios.Run("Good night").IsComplete);
            }
        }

        /// <summary>
        /// A new box without any file starts, sends nothing, and explains in English what is missing.
        /// </summary>
        [TestMethod]
        public void WithoutAnyFile_StartsAndExplainsInEnglish()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = new(module, null, null, null, null))
            {
                WaitUntil(() => module.HelloCount == 1);
                Assert.IsTrue(box.Devices.CloseAll().IsComplete);

                try
                {
                    box.Scenarios.Run("Good night");
                    Assert.IsTrue(false, "Le scénario aurait dû être introuvable.");
                }
                catch (ScenarioNotFoundException error)
                {
                    Assert.AreEqual("The scenario Good night does not exist.", box.Messages.Describe(error));
                }

                Assert.AreEqual("", module.Orders);
            }
        }

        /// <summary>
        /// The number of devices accepted comes from technical.json: with 1, only the first of the three examples is asked.
        /// </summary>
        [TestMethod]
        public void MaxDevices_OfTheTechnicalSettingsLimitsTheHouse()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = new(module, ExampleConfiguration.Devices, null, null, null, technical: "{\"schemaVersion\":1,\"maxDevices\":1}"))
            {
                WaitUntil(() => module.ReadCount == 1);
                Thread.Sleep(50);

                Assert.AreEqual(1, module.ReadCount);
                Assert.Contains("Trop d'appareils : 1 au maximum.", box.Display.AllMessages);
            }
        }

        /// <summary>
        /// With the "group" mode, the scenario of the file closes the three examples with a single message, once they have
        /// joined their group.
        /// </summary>
        [TestMethod]
        public void GroupMode_OfTheTechnicalSettingsCloseTheHouseAtOnce()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = InstallWith(module, "{\"schemaVersion\":1,\"sendingMode\":\"group\"}"))
            {
                WaitUntil(() => box.Display.AllMessages.Contains("prêt : 3 appareils"));

                Assert.IsTrue(box.Scenarios.Run("Good night").IsComplete);

                Assert.AreEqual("GCLOSE, ", module.GroupOrders);
                Assert.AreEqual("", module.Orders);
            }
        }

        /// <summary>
        /// With the "severalAtOnce" mode, the three orders leave although none has its answer yet. Without it, only the
        /// first one would.
        /// </summary>
        [TestMethod]
        public void SeveralAtOnceMode_OfTheTechnicalSettingsDoNotWaitForEachOther()
        {
            FakeZigbeeModule module = new();

            using (InstalledBox box = InstallWith(module, "{\"schemaVersion\":1,\"sendingMode\":\"severalAtOnce\"}"))
            {
                WaitUntil(() => module.ReadCount == 3);
                Thread.Sleep(50);
                module.LostReplies = 3;
                GroupCommandResultDto? result = null;
                Thread order = new(() => result = box.Scenarios.Run("Good night"));
                order.Start();
                WaitUntil(() => module.OrderCount == 3);
                Assert.IsNull(result);

                order.Join();
                Assert.AreEqual(3, result!.Failures.Length);
            }
        }

        /// <summary>
        /// The simulation has no group of the network. A box set to "group" says that its orders leave one by one,
        /// instead of letting someone believe that the mode was tried.
        /// </summary>
        [TestMethod]
        public void GroupMode_InSimulation_IsSaid()
        {
            const string Path = @"I:\technical.json";

            if (File.Exists(Path))
            {
                Assert.SkipTest("Une configuration existe déjà : ce test l'effacerait.");
            }

            RecordingStatusDisplay display = new();

            try
            {
                File.WriteAllText(Path, "{\"schemaVersion\":1,\"sendingMode\":\"group\"}");
                CompositionRoot.CreateSimulation(display, new RecordingErrorLog()).Dispose();
            }
            finally
            {
                File.Delete(Path);
            }

            Assert.Contains("sendingMode", display.AllMessages);
        }

        private static InstalledBox InstallWith(FakeZigbeeModule module, string technical)
        {
            return new InstalledBox(
                module,
                ExampleConfiguration.Devices,
                ExampleConfiguration.Groups,
                ExampleConfiguration.Scenarios,
                null,
                technical: technical);
        }

        /// <summary>The delivered example files, once the module has answered the first readings.</summary>
        private static InstalledBox Install(FakeZigbeeModule module, string? settings, MoveWatchOptions? watch = null, string? schedules = null, IClock? clock = null)
        {
            InstalledBox box = new(
                module,
                ExampleConfiguration.Devices,
                ExampleConfiguration.Groups,
                ExampleConfiguration.Scenarios,
                settings,
                watch,
                schedules,
                clock);
            WaitUntil(() => module.ReadCount == 3);
            Thread.Sleep(20);
            return box;
        }

        private static void WaitUntil(Condition condition)
        {
            for (int i = 0; i < 300 && !condition(); i++)
            {
                Thread.Sleep(10);
            }

            Assert.IsTrue(condition(), "Jamais arrivé.");
        }

        private delegate bool Condition();
    }
}
