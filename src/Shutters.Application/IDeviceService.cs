using System;
using Shutters.Application.Dto;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>Acts on the configured devices. Every position is a real opening, calibration included.</summary>
    public interface IDeviceService
    {
        /// <summary>
        /// A device stopped before the position it was asked for, once per order. Raised while a state is being
        /// received: a subscriber must not send an order.
        /// </summary>
        event ShutterBlockedHandler? ShutterBlocked;

        void Open(DeviceId id);

        void Close(DeviceId id);

        void Stop(DeviceId id);

        /// <summary>Sends nothing when the device is already stopped at this position.</summary>
        void GoTo(DeviceId id, Position position);

        void GoToFavorite(DeviceId id);

        /// <summary>Moves from the current position and stops at fully open.</summary>
        /// <exception cref="Domain.Exceptions.DevicePositionUnknownException">Nothing was sent.</exception>
        void Raise(DeviceId id, MoveStep step);

        /// <summary>Moves from the current position and stops at fully closed.</summary>
        /// <exception cref="Domain.Exceptions.DevicePositionUnknownException">Nothing was sent.</exception>
        void Lower(DeviceId id, MoveStep step);

        GroupCommandResultDto OpenAll();

        GroupCommandResultDto CloseAll();

        GroupCommandResultDto StopAll();

        GroupCommandResultDto GoToAll(Position position);

        GroupCommandResultDto RaiseAll(MoveStep step);

        GroupCommandResultDto LowerAll(MoveStep step);

        /// <summary>The same order for all of these devices.</summary>
        GroupCommandResultDto SendToEach(Device[] devices, DeviceOrder order);

        /// <summary>
        /// The devices that share the same order may receive it in a single message, depending on
        /// <see cref="GroupSendingOptions"/>. Nobody confirms it then: a device that did not hear it is not in the
        /// failures, and is found by <see cref="ReadSilentDevices"/>.
        /// </summary>
        /// <param name="orders">At the place of each device.</param>
        GroupCommandResultDto SendToEach(Device[] devices, DeviceOrder[] orders);

        /// <summary>
        /// Finds once what does not change between two uses, for a command that is sent often. The motors are not asked.
        /// </summary>
        PreparedCommand Prepare(Device[] devices, DeviceOrder order);

        /// <param name="orders">At the place of each device.</param>
        PreparedCommand Prepare(Device[] devices, DeviceOrder[] orders);

        /// <summary>The same as <see cref="SendToEach(Device[], DeviceOrder[])"/>, already prepared.</summary>
        GroupCommandResultDto Send(PreparedCommand command);

        /// <summary>Asks the motor.</summary>
        DeviceState ReadState(DeviceId id);

        /// <summary>
        /// Asks, once per order, each device that has given no end to its move for this time. One that stopped is then
        /// reported like any other, and one that does not answer is in the failures.
        /// </summary>
        GroupCommandResultDto ReadSilentDevices(TimeSpan silence);

        /// <summary>
        /// Last state received, without asking the motor. It is outdated when the device moved
        /// while it was unreachable, until the next reading.
        /// </summary>
        DeviceState GetKnownState(DeviceId id);
    }
}
