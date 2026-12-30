using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>
    /// Link to the shutters. Positions are motor positions, with 0 closed and 100 open:
    /// an implementation whose protocol does the opposite converts them itself.
    /// Any call can throw <see cref="Exceptions.ShutterUnreachableException"/>.
    /// </summary>
    public interface IShutterBus
    {
        event ShutterStateChangedHandler? StateChanged;

        void Open(ShutterId id);

        void Close(ShutterId id);

        void Stop(ShutterId id);

        void GoTo(ShutterId id, Position motorPosition);

        ShutterState ReadState(ShutterId id);
    }
}
