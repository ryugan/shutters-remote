using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NativeMemory = nanoFramework.Runtime.Native.GC;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// The processor is measured by what it leaves: a thread of the lowest priority counts without end, and counts less
    /// when the others work. The chip never rests meanwhile, so this is only for the debug mode and the load test.
    /// </summary>
    public sealed class ResourceMeter : IResourceMeter, IDisposable
    {
        private const string Drive = @"I:\";
        private const int Period = 250;

        private readonly Stopwatch _time = Stopwatch.StartNew();
        private readonly double _idleRate;
        private readonly uint _freeAtStart;

        // Protects the measures below.
        private readonly object _lock = new();
        private uint _leastFree;
        private int _loadSum;
        private int _loadCount;
        private int _peakLoad;
        private long _longestDelay;
        private int _count;
        private bool _isDisposed;

        /// <summary>Takes a second. Create it before the rest starts, to know what an idle processor counts.</summary>
        public ResourceMeter()
        {
            _freeAtStart = NativeMemory.Run(true);
            _leastFree = _freeAtStart;
            new Thread(Count) { Priority = ThreadPriority.Lowest }.Start();

            Thread.Sleep(Period);
            _idleRate = MeasureRate(4 * Period);
            new Thread(Watch) { Priority = ThreadPriority.AboveNormal }.Start();
        }

        public ResourceUsage Take()
        {
            return Take(MeasureDisk());
        }

        /// <summary>Leaves the disk at 0: reading it takes time, which would count in the next measure.</summary>
        public ResourceUsage TakeWithoutDisk()
        {
            return Take(0);
        }

        private ResourceUsage Take(long diskBytes)
        {
            lock (_lock)
            {
                int average = _loadCount == 0 ? 0 : _loadSum / _loadCount;
                ResourceUsage usage = new(_freeAtStart, _leastFree, diskBytes, average, _peakLoad, _longestDelay);
                _loadSum = 0;
                _loadCount = 0;
                _peakLoad = 0;
                _longestDelay = 0;

                return usage;
            }
        }

        public void Dispose()
        {
            _isDisposed = true;
        }

        private static long MeasureDisk()
        {
            long size = 0;

            foreach (string path in Directory.GetFiles(Drive))
            {
                size += new FileInfo(path).Length;
            }

            return size;
        }

        private void Count()
        {
            while (!_isDisposed)
            {
                _count++;
            }
        }

        private void Watch()
        {
            while (!_isDisposed)
            {
                long before = _time.ElapsedMilliseconds;
                double rate = MeasureRate(Period);
                long delay = _time.ElapsedMilliseconds - before - Period;
                int load = Math.Max(0, 100 - (int)(100 * rate / _idleRate));
                uint free = NativeMemory.Run(false);

                lock (_lock)
                {
                    _longestDelay = delay > _longestDelay ? delay : _longestDelay;
                    _peakLoad = Math.Max(_peakLoad, load);
                    _loadSum += load;
                    _loadCount++;
                    _leastFree = free < _leastFree ? free : _leastFree;
                }
            }
        }

        private double MeasureRate(int duration)
        {
            int count = _count;
            long start = _time.ElapsedMilliseconds;
            Thread.Sleep(duration);

            return (double)(_count - count) / (_time.ElapsedMilliseconds - start);
        }
    }
}
