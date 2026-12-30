using System;
using System.IO;
using nanoFramework.TestFramework;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    /// <summary>Real files, on the disk of the virtual device.</summary>
    [TestClass]
    public class FileErrorLogTests
    {
        private const string CurrentPath = @"I:\test-errors.log";
        private const string PreviousPath = @"I:\test-errors.old.log";

        /// <summary>
        /// Each start has its number, found again in the file: without a clock, it is what puts the lines in order.
        /// A start that does not follow a stop means that the power was cut or that the device crashed.
        /// </summary>
        [TestMethod]
        public void StartsAndStops_AreNumberedAcrossRestarts()
        {
            DeleteFiles();
            FakeClock clock = new();
            FileErrorLog log = CreateLog(clock);
            log.RecordStart("0.1.31");
            clock.AdvanceSeconds(90);
            log.RecordStop("redémarrage demandé");

            FileErrorLog afterRestart = CreateLog(clock);
            afterRestart.RecordStart("0.1.32");

            Assert.AreEqual(
                "#1 +0s DÉMARRAGE 0.1.31\n#1 +90s ARRÊT redémarrage demandé\n#2 +0s DÉMARRAGE 0.1.32\n",
                afterRestart.Read());
        }

        /// <summary>
        /// An error keeps what is needed to find the bug: where, which type, the message. It stays on one line, also
        /// shown on the console, and is still there after a restart.
        /// </summary>
        [TestMethod]
        public void Error_KeepsItsOriginTypeAndMessage()
        {
            DeleteFiles();
            RecordingStatusDisplay display = new();
            FileErrorLog log = CreateLog(new FakeClock(), display);
            log.RecordStart("0.1.31");
            log.Record("lecture", new InvalidOperationException("première\r\nseconde"));

            string text = CreateLog(new FakeClock()).Read();

            Assert.Contains("#1 +0s ERREUR lecture : System.InvalidOperationException : première  seconde", text);
            Assert.AreEqual(3, text.Split('\n').Length, text);
            Assert.Contains("première  seconde", display.LastMessage);
        }

        /// <summary>
        /// A bug in a loop must neither fill the log nor wear the memory out: 1000 errors give four lines, for the
        /// 1st, the 10th, the 100th and the 1000th.
        /// </summary>
        [TestMethod]
        public void RepeatedError_IsCountedInsteadOfWritten()
        {
            DeleteFiles();
            FileErrorLog log = CreateLog(new FakeClock());
            log.RecordStart("0.1.31");

            for (int i = 0; i < 1000; i++)
            {
                log.Record("boucle", new InvalidOperationException("toujours la même"));
            }

            string text = log.Read();
            Assert.AreEqual(6, text.Split('\n').Length, text);
            Assert.Contains("ERREUR répétée 1000 fois : boucle", text);
        }

        /// <summary>
        /// A message that changes each time defeats the counting. After 16 different errors, the log says that it
        /// stops until the next start.
        /// </summary>
        [TestMethod]
        public void DifferentErrors_AreLimitedPerStart()
        {
            DeleteFiles();
            FileErrorLog log = CreateLog(new FakeClock());
            log.RecordStart("0.1.31");

            for (int i = 0; i < 100; i++)
            {
                log.Record("boucle", new InvalidOperationException("numéro " + i.ToString() + "."));
            }

            string text = log.Read();
            Assert.Contains("numéro 15.", text);
            Assert.DoesNotContains("numéro 16.", text);
            Assert.AreEqual(19, text.Split('\n').Length, text);
            Assert.Contains("Trop d'erreurs différentes", text);
        }

        /// <summary>
        /// The promise made to the storage: whatever happens, 16 KB at most. The newest lines are kept, and the
        /// numbering goes on.
        /// </summary>
        [TestMethod]
        public void Log_NeverTakesMoreThanSixteenKilobytes()
        {
            DeleteFiles();
            FakeClock clock = new();
            string longMessage = new('é', 2000);
            FileErrorLog log = CreateLog(clock);

            for (int i = 0; i < 40; i++)
            {
                log = CreateLog(clock);
                log.RecordStart("0.1.31");
                log.Record("démarrage", new InvalidOperationException(longMessage));

                Assert.IsTrue(new FileInfo(CurrentPath).Length <= 8192, "current");
                Assert.IsTrue(!File.Exists(PreviousPath) || new FileInfo(PreviousPath).Length <= 8192, "previous");
            }

            Assert.IsTrue(File.Exists(PreviousPath));
            string text = log.Read();
            Assert.Contains("#40 +0s DÉMARRAGE", text);
            Assert.Contains("#39 +0s DÉMARRAGE", text);
            Assert.DoesNotContains("#1 +0s DÉMARRAGE", text);
        }

        /// <summary>The power was cut in the middle of a line: the next one starts on its own line.</summary>
        [TestMethod]
        public void CutLine_DoesNotSpoilTheNextOne()
        {
            DeleteFiles();
            File.WriteAllText(CurrentPath, "#7 +0s DÉMARRAGE 0.1.31\n#7 +5s ERR");
            FileErrorLog log = CreateLog(new FakeClock());

            log.RecordStart("0.1.31");

            Assert.AreEqual("#7 +0s DÉMARRAGE 0.1.31\n#7 +5s ERR\n#8 +0s DÉMARRAGE 0.1.31\n", log.Read());
        }

        /// <summary>
        /// The log is there to help, not to add a failure: when nothing can be written, the device goes on and the
        /// console says it once.
        /// </summary>
        [TestMethod]
        public void UnwritableLog_NeverThrows()
        {
            DeleteFiles();
            RecordingStatusDisplay display = new();
            FileErrorLog log = new(@"Z:\errors.log", @"Z:\errors.old.log", new FakeClock(), display);

            log.RecordStart("0.1.31");
            log.Record("lecture", new InvalidOperationException("perdu"));
            log.RecordStop("fin");

            Assert.AreEqual("", log.Read());
            Assert.Contains("perdu", display.AllMessages);

            // The start, why the log cannot be used, the error, the stop.
            Assert.AreEqual(4, display.Count, display.AllMessages);
        }

        /// <summary>Called by each test: a [Setup] method runs once for the whole class.</summary>
        [Cleanup]
        public void DeleteFiles()
        {
            File.Delete(CurrentPath);
            File.Delete(PreviousPath);
        }

        private static FileErrorLog CreateLog(FakeClock clock, RecordingStatusDisplay? display = null)
        {
            return new FileErrorLog(CurrentPath, PreviousPath, clock, display ?? new RecordingStatusDisplay());
        }
    }
}
