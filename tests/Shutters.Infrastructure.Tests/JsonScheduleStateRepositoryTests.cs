using System;
using System.IO;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonScheduleStateRepositoryTests
    {
        private const string Path = @"I:\test.state.json";

        /// <summary>What is written is read again, to the last digit of the date.</summary>
        [TestMethod]
        public void SavedState_IsLoadedAgain()
        {
            DateTime lastCheck = TestTime.At("2027-01-15 06:30").AddTicks(1234567);

            AssertSavedAndLoaded(new ScheduleState(true, false, lastCheck));
            AssertSavedAndLoaded(new ScheduleState(false, true, DateTime.MinValue));
        }

        /// <summary>A new box has no file: active, occupied, nothing checked, and nothing to say about it.</summary>
        [TestMethod]
        public void MissingFile_IsNormal()
        {
            AssertDefault(null, "");
        }

        /// <summary>The power was cut during the writing: the box starts with the defaults and says so.</summary>
        [TestMethod]
        public void DamagedFile_MeansTheDefaults()
        {
            const string Message =
                "Attention : l'état des programmations était illisible, passage sur l'état par défaut (programmations actives, maison occupée) pour la continuité de service.\n";

            AssertDefault("", Message);
            AssertDefault("{\"schemaVersion\":1,\"isSusp", Message);
            AssertDefault("{\"schemaVersion\":1}", Message);
            AssertDefault("{\"schemaVersion\":1,\"isSuspended\":true,\"isAway\":true,\"lastCheck\":\"soon\"}", Message);
            AssertDefault("{\"schemaVersion\":1,\"isSuspended\":true,\"isAway\":true,\"lastCheck\":\"-1\"}", Message);
        }

        /// <summary>A disk that cannot be written is explained and stops nothing.</summary>
        [TestMethod]
        public void UnwritableDisk_IsExplained()
        {
            RecordingStatusDisplay display = new();

            new JsonScheduleStateRepository(@"Z:\nowhere\state.json", display).Save(new ScheduleState(true, true, DateTime.MinValue));

            Assert.IsTrue(display.LastMessage.StartsWith("État des programmations non enregistré : "), display.LastMessage);
        }

        private static void AssertSavedAndLoaded(ScheduleState state)
        {
            RecordingStatusDisplay display = new();

            try
            {
                new JsonScheduleStateRepository(Path, display).Save(state);
                ScheduleState loaded = new JsonScheduleStateRepository(Path, display).Load();

                Assert.AreEqual("", display.AllMessages);
                Assert.AreEqual(state.IsSuspended, loaded.IsSuspended);
                Assert.AreEqual(state.IsAway, loaded.IsAway);
                Assert.AreEqual(state.LastCheck.Ticks, loaded.LastCheck.Ticks);
            }
            finally
            {
                File.Delete(Path);
            }
        }

        private static void AssertDefault(string? text, string messages)
        {
            RecordingStatusDisplay display = new();

            try
            {
                if (text != null)
                {
                    File.WriteAllText(Path, text);
                }

                ScheduleState state = new JsonScheduleStateRepository(Path, display).Load();

                Assert.IsFalse(state.IsSuspended);
                Assert.IsFalse(state.IsAway);
                Assert.AreEqual(DateTime.MinValue.Ticks, state.LastCheck.Ticks);
                Assert.AreEqual(messages, display.AllMessages);
            }
            finally
            {
                if (File.Exists(Path))
                {
                    File.Delete(Path);
                }
            }
        }
    }
}
