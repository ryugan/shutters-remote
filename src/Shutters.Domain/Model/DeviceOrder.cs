using System;

namespace Shutters.Domain.Model
{
    /// <summary>
    /// What one or several devices are asked for. The devices that share the same instance can receive it in a single
    /// message.
    /// </summary>
    public sealed class DeviceOrder
    {
        public static readonly DeviceOrder Open = new(DeviceOrderType.Open);
        public static readonly DeviceOrder Close = new(DeviceOrderType.Close);
        public static readonly DeviceOrder Stop = new(DeviceOrderType.Stop);
        public static readonly DeviceOrder GoToFavorite = new(DeviceOrderType.GoToFavorite);

        private DeviceOrder(DeviceOrderType type, Position? position = null, MoveStep? step = null)
        {
            Type = type;
            Position = position;
            Step = step;
        }

        public DeviceOrderType Type { get; }

        /// <summary>Only for "go to".</summary>
        public Position? Position { get; }

        /// <summary>Only for "raise" and "lower".</summary>
        public MoveStep? Step { get; }

        public static DeviceOrder GoTo(Position position)
        {
            return new DeviceOrder(DeviceOrderType.GoTo, position ?? throw new ArgumentNullException(nameof(position)));
        }

        public static DeviceOrder Raise(MoveStep step)
        {
            return new DeviceOrder(DeviceOrderType.Raise, null, step ?? throw new ArgumentNullException(nameof(step)));
        }

        public static DeviceOrder Lower(MoveStep step)
        {
            return new DeviceOrder(DeviceOrderType.Lower, null, step ?? throw new ArgumentNullException(nameof(step)));
        }
    }
}
