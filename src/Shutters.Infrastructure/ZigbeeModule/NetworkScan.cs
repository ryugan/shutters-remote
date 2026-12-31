using System.Collections;
using System.Threading;
using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The search in progress. The reading thread fills it while another waits.</summary>
    internal sealed class NetworkScan
    {
        private readonly ArrayList _found = new();
        private readonly ManualResetEvent _ended = new(false);
        private int _expectedCount = -1;

        public void Add(DeviceId id, string type)
        {
            lock (_found)
            {
                foreach (FoundDevice known in _found)
                {
                    if (known.Id.Equals(id))
                    {
                        return;
                    }
                }

                _found.Add(new FoundDevice(id, type));
            }
        }

        /// <summary>The module says how many it sent, so that a lost line is noticed.</summary>
        public void End(int count)
        {
            _expectedCount = count;
            _ended.Set();
        }

        public bool WaitEnd(int timeout)
        {
            return _ended.WaitOne(timeout, false);
        }

        public ScanResult GetResult()
        {
            lock (_found)
            {
                FoundDevice[] devices = new FoundDevice[_found.Count];

                for (int i = 0; i < devices.Length; i++)
                {
                    devices[i] = (FoundDevice)_found[i];
                }

                return new ScanResult(devices, devices.Length == _expectedCount);
            }
        }
    }
}
