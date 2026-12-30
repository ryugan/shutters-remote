using System;
using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public class ShutterStateChangedEventArgs : EventArgs
    {
        public ShutterStateChangedEventArgs(ShutterId shutterId, ShutterState motorState)
        {
            ShutterId = shutterId;
            MotorState = motorState;
        }

        public ShutterId ShutterId { get; }

        /// <summary>State in motor positions, before calibration.</summary>
        public ShutterState MotorState { get; }
    }
}
