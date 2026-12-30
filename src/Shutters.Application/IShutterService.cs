using Shutters.Application.Dto;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>Acts on the configured shutters. Every position is a real opening, calibration included.</summary>
    public interface IShutterService
    {
        void Open(ShutterId id);

        void Close(ShutterId id);

        void Stop(ShutterId id);

        /// <summary>Sends nothing when the shutter is already stopped at this position.</summary>
        void GoTo(ShutterId id, Position position);

        void GoToFavorite(ShutterId id);

        GroupCommandResultDto OpenAll();

        GroupCommandResultDto CloseAll();

        GroupCommandResultDto StopAll();

        GroupCommandResultDto GoToAll(Position position);

        /// <summary>Asks the motor.</summary>
        ShutterState ReadState(ShutterId id);

        /// <summary>
        /// Last state received, without asking the motor. It is outdated when the shutter moved
        /// while it was unreachable, until the next reading.
        /// </summary>
        ShutterState GetKnownState(ShutterId id);
    }
}
