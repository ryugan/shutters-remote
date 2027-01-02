using System;
using System.IO;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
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
        /// Once the device has the time, each line gives the date in UTC, to compare it with what happened in the
        /// house. The elapsed time stays: it does not jump when the date arrives.
        /// </summary>
        [TestMethod]
        public void Lines_AreDatedOnceTheTimeIsKnown()
        {
            FakeClock clock = FakeClock.WithoutTime();
            FileErrorLog log = CreateLog(clock);
            log.RecordStart("a");
            clock.AdvanceSeconds(90);
            clock.Set("2027-01-01 06:30");
            log.RecordStop(LogLevel.Information, "b");

            Assert.AreEqual("#1 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE a\n#1 [+90.000s 2027-01-01 06:30:00Z][INFORMATION][FileErrorLog] : ARRÊT b\n", log.Read());
        }

        /// <summary>
        /// Each start has its number, found again in the file: without a clock, it is what puts the lines in order.
        /// A start that does not follow a stop means that the power was cut or that the device crashed.
        /// </summary>
        [TestMethod]
        public void StartsAndStops_AreNumberedAcrossRestarts()
        {
            DeleteFiles();
            FakeClock clock = FakeClock.WithoutTime();
            FileErrorLog log = CreateLog(clock);
            log.RecordStart("0.1.31");
            clock.AdvanceSeconds(90);
            log.RecordStop(LogLevel.Information, "redémarrage demandé");

            FileErrorLog afterRestart = CreateLog(clock);
            afterRestart.RecordStart("0.1.32");

            Assert.AreEqual(
                "#1 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE 0.1.31\n#1 [+90.000s][INFORMATION][FileErrorLog] : ARRÊT redémarrage demandé\n#2 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE 0.1.32\n",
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
            FileErrorLog log = CreateLog(FakeClock.WithoutTime(), display);
            log.RecordStart("0.1.31");
            log.Record("lecture", new InvalidOperationException("première\r\nseconde"));

            string text = CreateLog(FakeClock.WithoutTime()).Read();

            Assert.Contains("#1 [+0.000s][ERROR][lecture] : System.InvalidOperationException : première  seconde", text);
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
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());
            log.RecordStart("0.1.31");

            for (int i = 0; i < 1000; i++)
            {
                log.Record("boucle", new InvalidOperationException("toujours la même"));
            }

            string text = log.Read();
            Assert.AreEqual(6, text.Split('\n').Length, text);
            Assert.Contains("[ERROR][boucle] : Répétée 1000 fois : ", text);
        }

        /// <summary>
        /// A message that changes each time defeats the counting. After 16 different errors, the log says that it
        /// stops until the next start.
        /// </summary>
        [TestMethod]
        public void DifferentErrors_AreLimitedPerStart()
        {
            DeleteFiles();
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());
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
            FakeClock clock = FakeClock.WithoutTime();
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
            Assert.Contains("#40 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE", text);
            Assert.Contains("#39 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE", text);
            Assert.DoesNotContains("#1 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE", text);
        }

        /// <summary>The power was cut in the middle of a line: the next one starts on its own line.</summary>
        [TestMethod]
        public void CutLine_DoesNotSpoilTheNextOne()
        {
            DeleteFiles();
            File.WriteAllText(CurrentPath, "#7 +0s DÉMARRAGE 0.1.31\n#7 +5s ERR");
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());

            log.RecordStart("0.1.31");

            Assert.AreEqual("#7 +0s DÉMARRAGE 0.1.31\n#7 +5s ERR\n#8 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE 0.1.31\n", log.Read());
        }

        /// <summary>
        /// A new device has no file. Reading gives nothing, and the first line creates the file, even when it is an error
        /// that happened before the start was recorded.
        /// </summary>
        [TestMethod]
        public void MissingFile_IsCreatedByTheFirstLine()
        {
            DeleteFiles();
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());
            Assert.AreEqual("", log.Read());

            log.Record("lecture", new InvalidOperationException("bogue"));

            Assert.IsTrue(File.Exists(CurrentPath));
            Assert.IsFalse(File.Exists(PreviousPath));
            Assert.StartsWith("#1 [+0.000s][ERROR][lecture]", log.Read());
        }

        /// <summary>
        /// The current file was removed but the previous one is still there: the numbering goes on from it. The same for a
        /// file that exists but is empty.
        /// </summary>
        [TestMethod]
        public void MissingOrEmptyCurrentFile_GoesOnFromThePreviousOne()
        {
            DeleteFiles();
            File.WriteAllText(PreviousPath, "#7 +0s DÉMARRAGE a\n");
            CreateLog(FakeClock.WithoutTime()).RecordStart("b");
            Assert.AreEqual("#7 +0s DÉMARRAGE a\n#8 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE b\n", CreateLog(FakeClock.WithoutTime()).Read());

            File.WriteAllText(CurrentPath, "");
            CreateLog(FakeClock.WithoutTime()).RecordStart("c");
            Assert.AreEqual("#7 +0s DÉMARRAGE a\n#8 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE c\n", CreateLog(FakeClock.WithoutTime()).Read());
        }

        /// <summary>
        /// Someone opened the file on a PC and saved it with other line ends: Windows, old Mac, mixed, or none at the end.
        /// The lines stay apart and the last start is still found.
        /// </summary>
        [TestMethod]
        public void OtherLineEnds_KeepTheLinesApart()
        {
            string[] texts =
            [
                "#7 +0s DÉMARRAGE a\r\n#8 +0s ARRÊT b\r\n",
                "#7 +0s DÉMARRAGE a\r#8 +0s ARRÊT b\r",
                "#7 +0s DÉMARRAGE a\n\r#8 +0s ARRÊT b\r\r\n\n",
                "#7 +0s DÉMARRAGE a\r\n#8 +0s ARRÊT b\r",
                "#7 +0s DÉMARRAGE a\n#8 +0s ARRÊT b",
            ];

            foreach (string text in texts)
            {
                DeleteFiles();
                File.WriteAllText(CurrentPath, text);

                AssertGoesOnAfterEight(text);
            }
        }

        /// <summary>
        /// Someone saved the file on a PC in another encoding. The text stays readable, accents included, the lines added
        /// afterwards too, and the last start is still found.
        /// </summary>
        [TestMethod]
        public void OtherEncodings_StayReadable()
        {
            // "#7 +0s DÉMARRAGE a\n#8 +0s ARRÊT b\n" in each encoding, computed outside this code.
            byte[] utf8WithMark =
            [
                0xEF, 0xBB, 0xBF, 0x23, 0x37, 0x20, 0x2B, 0x30, 0x73, 0x20, 0x44, 0xC3, 0x89, 0x4D, 0x41, 0x52, 0x52,
                0x41, 0x47, 0x45, 0x20, 0x61, 0x0A, 0x23, 0x38, 0x20, 0x2B, 0x30, 0x73, 0x20, 0x41, 0x52, 0x52, 0xC3,
                0x8A, 0x54, 0x20, 0x62, 0x0A
            ];
            byte[] ansi =
            [
                0x23, 0x37, 0x20, 0x2B, 0x30, 0x73, 0x20, 0x44, 0xC9, 0x4D, 0x41, 0x52, 0x52, 0x41, 0x47, 0x45, 0x20,
                0x61, 0x0A, 0x23, 0x38, 0x20, 0x2B, 0x30, 0x73, 0x20, 0x41, 0x52, 0x52, 0xCA, 0x54, 0x20, 0x62, 0x0A
            ];
            byte[] utf16 =
            [
                0xFF, 0xFE, 0x23, 0x00, 0x37, 0x00, 0x20, 0x00, 0x2B, 0x00, 0x30, 0x00, 0x73, 0x00, 0x20, 0x00, 0x44,
                0x00, 0xC9, 0x00, 0x4D, 0x00, 0x41, 0x00, 0x52, 0x00, 0x52, 0x00, 0x41, 0x00, 0x47, 0x00, 0x45, 0x00,
                0x20, 0x00, 0x61, 0x00, 0x0A, 0x00, 0x23, 0x00, 0x38, 0x00, 0x20, 0x00, 0x2B, 0x00, 0x30, 0x00, 0x73,
                0x00, 0x20, 0x00, 0x41, 0x00, 0x52, 0x00, 0x52, 0x00, 0xCA, 0x00, 0x54, 0x00, 0x20, 0x00, 0x62, 0x00,
                0x0A, 0x00
            ];
            byte[] utf16BigEndian =
            [
                0xFE, 0xFF, 0x00, 0x23, 0x00, 0x37, 0x00, 0x20, 0x00, 0x2B, 0x00, 0x30, 0x00, 0x73, 0x00, 0x20, 0x00,
                0x44, 0x00, 0xC9, 0x00, 0x4D, 0x00, 0x41, 0x00, 0x52, 0x00, 0x52, 0x00, 0x41, 0x00, 0x47, 0x00, 0x45,
                0x00, 0x20, 0x00, 0x61, 0x00, 0x0A, 0x00, 0x23, 0x00, 0x38, 0x00, 0x20, 0x00, 0x2B, 0x00, 0x30, 0x00,
                0x73, 0x00, 0x20, 0x00, 0x41, 0x00, 0x52, 0x00, 0x52, 0x00, 0xCA, 0x00, 0x54, 0x00, 0x20, 0x00, 0x62,
                0x00, 0x0A
            ];

            foreach (byte[] bytes in new byte[][] { utf8WithMark, ansi, utf16, utf16BigEndian })
            {
                DeleteFiles();
                File.WriteAllBytes(CurrentPath, bytes);

                AssertGoesOnAfterEight(bytes.Length.ToString() + " bytes");
            }
        }

        /// <summary>
        /// A file full of anything, as after a storage fault: nothing throws and the new line can be read. It starts
        /// again from 1, since no start can be found.
        /// </summary>
        [TestMethod]
        public void DamagedFile_DoesNotPreventTheNextLines()
        {
            DeleteFiles();
            byte[] bytes = new byte[512];

            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)(i * 37);
            }

            File.WriteAllBytes(CurrentPath, bytes);
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());
            log.RecordStart("c");

            Assert.EndsWith("\n#1 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE c\n", log.Read());
        }

        /// <summary>
        /// A file bigger than the limit was not written by this code. It is dropped rather than kept as the previous one:
        /// the 16 KB hold in that case too.
        /// </summary>
        [TestMethod]
        public void OversizedFile_IsDropped()
        {
            DeleteFiles();
            File.WriteAllBytes(CurrentPath, new byte[20000]);
            File.WriteAllBytes(PreviousPath, new byte[20000]);
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());

            log.RecordStart("c");

            Assert.AreEqual("#1 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE c\n", log.Read());
            Assert.IsFalse(File.Exists(PreviousPath));
        }

        /// <summary>
        /// The main thread and the two threads of the link can fail at the same time. Every error is there, each on its
        /// own line, none mixed with another. The slow display forces the threads to meet.
        /// </summary>
        [TestMethod]
        public void SeveralThreads_DoNotMixTheirLines()
        {
            DeleteFiles();
            SlowStatusDisplay display = new();
            FileErrorLog log = CreateLog(FakeClock.WithoutTime(), display);
            Thread[] threads = new Thread[3];

            for (int i = 0; i < threads.Length; i++)
            {
                string origin = "fil" + i.ToString();
                threads[i] = new Thread(() =>
                {
                    for (int j = 0; j < 5; j++)
                    {
                        log.Record(origin, new InvalidOperationException("bogue" + j.ToString() + "."));
                    }
                });
            }

            foreach (Thread thread in threads)
            {
                thread.Start();
            }

            foreach (Thread thread in threads)
            {
                thread.Join();
            }

            string text = log.Read();
            string[] lines = text.Split('\n');
            Assert.IsFalse(display.WasCalledByTwoThreadsAtOnce);
            Assert.AreEqual(16, lines.Length, text);

            for (int i = 0; i < 15; i++)
            {
                Assert.StartsWith("#1 [+0.000s][ERROR][fil", lines[i]);
            }

            for (int i = 0; i < threads.Length; i++)
            {
                for (int j = 0; j < 5; j++)
                {
                    Assert.Contains("fil" + i.ToString() + "] : System.InvalidOperationException : bogue" + j.ToString() + ".", text);
                }
            }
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
            FileErrorLog log = new(@"Z:\errors.log", @"Z:\errors.old.log", FakeClock.WithoutTime(), display);

            log.RecordStart("0.1.31");
            log.Record("lecture", new InvalidOperationException("perdu"));
            log.RecordStop(LogLevel.Information, "fin");

            Assert.AreEqual("", log.Read());
            Assert.Contains("perdu", display.AllMessages);

            // The start, why the log cannot be used, the error, the stop.
            Assert.AreEqual(4, display.Count, display.AllMessages);
        }

        /// <summary>
        /// The file is there but cannot be read: it counts as empty and the device goes on. The console says it once,
        /// otherwise a lost log would look like a box without errors.
        /// </summary>
        [TestMethod]
        public void UnreadableLog_IsSaidOnce()
        {
            DeleteFiles();
            RecordingStatusDisplay display = new();
            FileErrorLog log = CreateLog(FakeClock.WithoutTime(), display);
            log.RecordStart("a");
            int count = display.Count;

            using (FileStream holder = new(CurrentPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.AreEqual("", log.Read());
                log.Read();
            }

            Assert.AreEqual(count + 1, display.Count, display.AllMessages);
            Assert.AreEqual("4 FileErrorLog", display.LastLevelAndSource);
            Assert.Contains(CurrentPath, display.LastMessage);
            Assert.Contains("DÉMARRAGE a", log.Read());
        }

        private static void AssertGoesOnAfterEight(string context)
        {
            FileErrorLog log = CreateLog(FakeClock.WithoutTime());
            log.RecordStart("c");

            Assert.AreEqual("#7 +0s DÉMARRAGE a\n#8 +0s ARRÊT b\n#9 [+0.000s][INFORMATION][FileErrorLog] : DÉMARRAGE c\n", log.Read(), context);
        }

        /// <summary>Called by each test: a [Setup] method runs once for the whole class.</summary>
        private static void DeleteFiles()
        {
            File.Delete(CurrentPath);
            File.Delete(PreviousPath);
        }

        private static FileErrorLog CreateLog(FakeClock clock, IStatusDisplay? display = null)
        {
            return new FileErrorLog(CurrentPath, PreviousPath, clock, display ?? new RecordingStatusDisplay());
        }
    }
}
