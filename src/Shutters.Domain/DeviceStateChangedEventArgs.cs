using System;
using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public class DeviceStateChangedEventArgs : EventArgs
    {
        public DeviceStateChangedEventArgs(DeviceId deviceId, DeviceState motorState)
        {
            DeviceId = deviceId;
            MotorState = motorState;
        }

        public DeviceId DeviceId { get; }

        /// <summary>State in motor positions, before calibration.</summary>
        public DeviceState MotorState { get; }
    }
}
