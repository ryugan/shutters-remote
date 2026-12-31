using System;
using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>In debug mode, traces what the program uses of the chip, in its own thread.</summary>
    public sealed class ResourceWatch : IDisposable
    {
        private readonly IResourceMeter _meter;
        private readonly IStatusDisplay _display;
        private readonly IErrorLog _errors;
        private readonly TimeSpan _period;
        private readonly ManualResetEvent _stop = new(false);

        public ResourceWatch(IResourceMeter meter, IStatusDisplay display, IErrorLog errors, TimeSpan period)
        {
            _meter = meter ?? throw new ArgumentNullException(nameof(meter));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _errors = errors ?? throw new ArgumentNullException(nameof(errors));
            _period = period;
        }

        public void Start()
        {
            new Thread(Watch).Start();
        }

        public void Dispose()
        {
            _stop.Set();
            (_meter as IDisposable)?.Dispose();
        }

        private void Watch()
        {
            while (!_stop.WaitOne((int)(_period.Ticks / TimeSpan.TicksPerMillisecond), false))
            {
                try
                {
                    _display.ShowMessage(LogLevel.Debug, nameof(ResourceWatch), Describe(_meter.Take()));
                }
                catch (Exception error)
                {
                    // A measure that fails must not take away the next ones.
                    _errors.Record(nameof(ResourceWatch), error);
                }
            }
        }

        private static string Describe(ResourceUsage usage)
        {
            return "Mémoire utilisée au plus : " + usage.PeakMemory.ToString() + " octets, il en restait "
                + usage.LeastFree.ToString() + ". Disque : " + usage.DiskBytes.ToString() + " octets. Processeur : "
                + usage.AverageLoad.ToString() + " % en moyenne, " + usage.PeakLoad.ToString()
                + " % au plus. Attente la plus longue : " + usage.LongestDelay.ToString() + " ms.";
        }
    }
}
