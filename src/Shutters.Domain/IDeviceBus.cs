using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>
    /// Link to the devices. Positions are motor positions, with 0 closed and 100 open:
    /// an implementation whose protocol does the opposite converts them itself.
    /// Any call can throw <see cref="Exceptions.DeviceCommandException"/>.
    /// </summary>
    public interface IDeviceBus
    {
        event DeviceStateChangedHandler? StateChanged;

        void Open(DeviceId id);

        void Close(DeviceId id);

        void Stop(DeviceId id);

        void GoTo(DeviceId id, Position motorPosition);

        DeviceState ReadState(DeviceId id);
    }
}
