using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>
    /// A link that can reach several devices with one message. Nobody confirms such an order: a device that did not
    /// hear it is only noticed by its silence.
    /// </summary>
    public interface IDeviceGroupBus
    {
        /// <summary>
        /// Returns the number of the group made of exactly these devices, or 0 when there is none. It never changes: it
        /// can be kept, unlike <see cref="IsGroupReady"/>.
        /// </summary>
        int FindGroup(DeviceId[] ids);

        /// <summary>True when every device has joined the group. To be asked before each message.</summary>
        bool IsGroupReady(int group);

        /// <param name="type">Open, close, stop or go to: the others depend on each device.</param>
        /// <param name="motorPosition">Only for "go to".</param>
        /// <exception cref="Exceptions.DeviceCommandException">The order did not leave. It names one of the devices.</exception>
        void SendToGroup(int group, DeviceOrderType type, Position? motorPosition);
    }
}
