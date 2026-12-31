using System;
using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public class DevicesReadEventArgs : EventArgs
    {
        public DevicesReadEventArgs(DeviceId[] silentIds)
        {
            SilentIds = silentIds;
        }

        /// <summary>The devices that gave no answer, even the second time.</summary>
        public DeviceId[] SilentIds { get; }
    }
}
