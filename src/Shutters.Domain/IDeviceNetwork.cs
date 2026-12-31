using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>The network of the devices, to find out what is wrong with it. It only reads.</summary>
    public interface IDeviceNetwork
    {
        /// <summary>Raised once every configured device was asked for its state, at startup and after a lost link.</summary>
        event DevicesReadHandler? DevicesRead;

        /// <summary>Asks the network who is there. It can last a minute, and never throws for a silent network.</summary>
        ScanResult Scan();
    }
}
