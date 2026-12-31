using System;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    /// <summary>
    /// Simulated devices whose positions are computed from the clock, without a thread.
    /// The end of a move is therefore signalled by the first call that follows it.
    /// </summary>
    public class SimulatedDeviceBus : IDeviceBus
    {
        private readonly IClock _clock;
        private readonly SimulatedMotor[] _motors;

        public SimulatedDeviceBus(IClock clock, SimulationOptions options)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            _motors = new SimulatedMotor[options.DeviceIds.Length];

            for (int i = 0; i < _motors.Length; i++)
            {
                _motors[i] = new SimulatedMotor(options.DeviceIds[i], options.InitialPosition, options.FullTravelTime);
            }
        }

        public event DeviceStateChangedHandler? StateChanged;

        /// <summary>Signals the moves that have ended since the last call.</summary>
        public void Advance()
        {
            foreach (SimulatedMotor motor in _motors)
            {
                if (motor.TryFinishMove(_clock.Uptime))
                {
                    SignalState(motor);
                }
            }
        }

        public void Open(DeviceId id)
        {
            GoTo(id, Position.Open);
        }

        public void Close(DeviceId id)
        {
            GoTo(id, Position.Closed);
        }

        public void Stop(DeviceId id)
        {
            Advance();
            Stop(FindReachableMotor(id));
        }

        public void GoTo(DeviceId id, Position motorPosition)
        {
            Advance();
            Move(FindReachableMotor(id), motorPosition);
        }

        public DeviceState ReadState(DeviceId id)
        {
            Advance();
            return FindReachableMotor(id).GetState(_clock.Uptime);
        }

        /// <summary>The wall remote talks to the motor directly, even when the bus cannot reach it.</summary>
        public void PressWallRemote(DeviceId id, WallRemoteButton button)
        {
            Advance();
            SimulatedMotor motor = FindMotor(id);

            switch (button)
            {
                case WallRemoteButton.Up:
                    Move(motor, Position.Open);
                    break;
                case WallRemoteButton.Down:
                    Move(motor, Position.Closed);
                    break;
                default:
                    Stop(motor);
                    break;
            }
        }

        public void SetReachable(DeviceId id, bool isReachable)
        {
            Advance();
            FindMotor(id).IsReachable = isReachable;
        }

        private void Move(SimulatedMotor motor, Position target)
        {
            if (motor.GetState(_clock.Uptime).Position.Equals(target))
            {
                Stop(motor);
                return;
            }

            motor.MoveTo(target, _clock.Uptime);
            SignalState(motor);
        }

        private void Stop(SimulatedMotor motor)
        {
            if (motor.GetState(_clock.Uptime).Movement == DeviceMovement.Stopped)
            {
                return;
            }

            motor.Stop(_clock.Uptime);
            SignalState(motor);
        }

        private void SignalState(SimulatedMotor motor)
        {
            if (!motor.IsReachable)
            {
                return;
            }

            StateChanged?.Invoke(this, new DeviceStateChangedEventArgs(motor.Id, motor.GetState(_clock.Uptime)));
        }

        private SimulatedMotor FindReachableMotor(DeviceId id)
        {
            SimulatedMotor motor = FindMotor(id);

            if (!motor.IsReachable)
            {
                throw new DeviceCommandException(ErrorCode.DeviceUnreachable, id);
            }

            return motor;
        }

        private SimulatedMotor FindMotor(DeviceId id)
        {
            foreach (SimulatedMotor motor in _motors)
            {
                if (motor.Id.Equals(id))
                {
                    return motor;
                }
            }

            throw new DeviceCommandException(ErrorCode.DeviceUnreachable, id);
        }
    }
}
