using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Tests.TestDoubles;

namespace Shutters.Infrastructure.Tests
{
    [TestClass]
    public class ResourceWatchTests
    {
        /// <summary>The line gives what is used and what is left, at the level of the details.</summary>
        [TestMethod]
        public void Usage_IsTracedAsADetail()
        {
            RecordingStatusDisplay display = new();
            Run(new StubResourceMeter(), display, new RecordingErrorLog(), 1);

            Assert.StartsWith(
                "ResourceWatch Mémoire utilisée au plus : 200 octets, il en restait 800. Disque : 300 octets. "
                + "Processeur : 40 % en moyenne, 90 % au plus. Attente la plus longue : 15 ms.\n",
                display.DebugMessages);
            Assert.AreEqual("", display.AllMessages);
        }

        /// <summary>A measure that fails is recorded, and the next one is still traced.</summary>
        [TestMethod]
        public void FailedMeasure_DoesNotStopTheNextOnes()
        {
            RecordingStatusDisplay display = new();
            RecordingErrorLog errors = new();
            Run(new StubResourceMeter() { FailuresLeft = 1 }, display, errors, 2);

            Assert.AreEqual("ResourceWatch : bogue, ", errors.Errors);
            Assert.StartsWith("ResourceWatch Mémoire", display.DebugMessages);
        }

        /// <summary>The real meter, on the virtual device: possible values, and files counted.</summary>
        [TestMethod]
        public void Meter_GivesPossibleValues()
        {
            using ResourceMeter meter = new();
            Thread.Sleep(600);
            ResourceUsage usage = meter.Take();

            Assert.IsTrue(usage.LeastFree > 0 && usage.LeastFree <= usage.FreeAtStart);
            Assert.IsTrue(usage.AverageLoad >= 0 && usage.AverageLoad <= usage.PeakLoad && usage.PeakLoad <= 100);
            Assert.IsTrue(usage.DiskBytes >= 0 && usage.LongestDelay >= 0);
        }

        private static void Run(StubResourceMeter meter, RecordingStatusDisplay display, RecordingErrorLog errors, int count)
        {
            using ResourceWatch watch = new(meter, display, errors, TimeSpan.FromMilliseconds(10));
            watch.Start();

            for (int i = 0; i < 300 && meter.TakeCount <= count; i++)
            {
                Thread.Sleep(10);
            }

            Assert.IsTrue(meter.TakeCount > count, "Jamais arrivé.");
        }

        private sealed class StubResourceMeter : IResourceMeter
        {
            public int FailuresLeft { get; set; }

            public int TakeCount { get; private set; }

            public ResourceUsage Take()
            {
                TakeCount++;

                if (FailuresLeft > 0)
                {
                    FailuresLeft--;
                    throw new InvalidOperationException("bogue");
                }

                return new ResourceUsage(1000, 800, 300, 40, 90, 15);
            }
        }
    }
}
