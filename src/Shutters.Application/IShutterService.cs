using System;
using Shutters.Application.Dto;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>Acts on the configured shutters. Every position is a real opening, calibration included.</summary>
    public interface IShutterService
    {
        /// <summary>
        /// A shutter stopped before the position it was asked for, once per order. Raised while a state is being
        /// received: a subscriber must not send an order.
        /// </summary>
        event ShutterBlockedHandler? ShutterBlocked;

        void Open(ShutterId id);

        void Close(ShutterId id);

        void Stop(ShutterId id);

        /// <summary>Sends nothing when the shutter is already stopped at this position.</summary>
        void GoTo(ShutterId id, Position position);

        void GoToFavorite(ShutterId id);

        /// <summary>Moves from the current position and stops at fully open.</summary>
        /// <exception cref="Domain.Exceptions.ShutterPositionUnknownException">Nothing was sent.</exception>
        void Raise(ShutterId id, MoveStep step);

        /// <summary>Moves from the current position and stops at fully closed.</summary>
        /// <exception cref="Domain.Exceptions.ShutterPositionUnknownException">Nothing was sent.</exception>
        void Lower(ShutterId id, MoveStep step);

        GroupCommandResultDto OpenAll();

        GroupCommandResultDto CloseAll();

        GroupCommandResultDto StopAll();

        GroupCommandResultDto GoToAll(Position position);

        GroupCommandResultDto RaiseAll(MoveStep step);

        GroupCommandResultDto LowerAll(MoveStep step);

        /// <summary>Asks the motor.</summary>
        ShutterState ReadState(ShutterId id);

        /// <summary>
        /// Asks, once per order, each shutter that has given no end to its move for this time. One that stopped is then
        /// reported like any other, and one that does not answer is in the failures.
        /// </summary>
        GroupCommandResultDto ReadSilentShutters(TimeSpan silence);

        /// <summary>
        /// Last state received, without asking the motor. It is outdated when the shutter moved
        /// while it was unreachable, until the next reading.
        /// </summary>
        ShutterState GetKnownState(ShutterId id);
    }
}
