using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>A network whose devices are chosen by the test.</summary>
    public class StubDeviceNetwork : IDeviceNetwork
    {
        public event DevicesReadHandler? DevicesRead;

        public ScanResult Result { get; set; } = new([], true);

        public int ScanCount { get; private set; }

        public ScanResult Scan()
        {
            ScanCount++;
            return Result;
        }

        public void EndReading(params DeviceId[] silentIds)
        {
            DevicesRead?.Invoke(this, new DevicesReadEventArgs(silentIds));
        }
    }
}
