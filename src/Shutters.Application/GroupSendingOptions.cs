using System;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>
    /// How an order for several devices leaves. By default one after the other, each one waiting for the answer to the
    /// previous one. The other ways are not tested on hardware.
    /// </summary>
    public sealed class GroupSendingOptions
    {
        /// <summary>With <see cref="SendingMode.SeveralAtOnce"/>.</summary>
        public const int SeveralOrders = 4;

        public GroupSendingOptions()
            : this(1, false)
        {
        }

        public GroupSendingOptions(int ordersAtOnce, bool usesGroups)
        {
            OrdersAtOnce = ordersAtOnce >= 1 ? ordersAtOnce : throw new ArgumentOutOfRangeException(nameof(ordersAtOnce));
            UsesGroups = usesGroups;
        }

        /// <summary>Orders that wait for their answer at the same time, on as many threads.</summary>
        public int OrdersAtOnce { get; }

        /// <summary>One message for all, when the devices form a group of the network.</summary>
        public bool UsesGroups { get; }

        public static GroupSendingOptions For(SendingMode mode)
        {
            if (mode == SendingMode.Unknown)
            {
                mode = TechnicalSettings.DefaultSendingMode;
            }

            return new GroupSendingOptions(mode == SendingMode.SeveralAtOnce ? SeveralOrders : 1, mode == SendingMode.Group);
        }
    }
}
