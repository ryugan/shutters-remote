using System;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    /// <summary>
    /// Simulated shutters whose positions are computed from the clock, without a thread.
    /// The end of a move is therefore signalled by the first call that follows it.
    /// </summary>
    public class SimulatedShutterBus : IShutterBus
    {
        private readonly IClock _clock;
        private readonly SimulatedMotor[] _motors;

        public SimulatedShutterBus(IClock clock, SimulationOptions options)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            _motors = new SimulatedMotor[options.ShutterIds.Length];

            for (int i = 0; i < _motors.Length; i++)
            {
                _motors[i] = new SimulatedMotor(options.ShutterIds[i], options.InitialPosition, options.FullTravelTime);
            }
        }

        public event ShutterStateChangedHandler? StateChanged;

        /// <summary>Signals the moves that have ended since the last call.</summary>
        public void Advance()
        {
            foreach (SimulatedMotor motor in _motors)
            {
                if (motor.TryFinishMove(_clock.UtcNow))
                {
                    SignalState(motor);
                }
            }
        }

        public void Open(ShutterId id)
        {
            GoTo(id, Position.Open);
        }

        public void Close(ShutterId id)
        {
            GoTo(id, Position.Closed);
        }

        public void Stop(ShutterId id)
        {
            Advance();
            Stop(FindReachableMotor(id));
        }

        public void GoTo(ShutterId id, Position motorPosition)
        {
            Advance();
            Move(FindReachableMotor(id), motorPosition);
        }

        public ShutterState ReadState(ShutterId id)
        {
            Advance();
            return FindReachableMotor(id).GetState(_clock.UtcNow);
        }

        /// <summary>The wall remote talks to the motor directly, even when the bus cannot reach it.</summary>
        public void PressWallRemote(ShutterId id, WallRemoteButton button)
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

        public void SetReachable(ShutterId id, bool isReachable)
        {
            Advance();
            FindMotor(id).IsReachable = isReachable;
        }

        private void Move(SimulatedMotor motor, Position target)
        {
            if (motor.GetState(_clock.UtcNow).Position.Equals(target))
            {
                Stop(motor);
                return;
            }

            motor.MoveTo(target, _clock.UtcNow);
            SignalState(motor);
        }

        private void Stop(SimulatedMotor motor)
        {
            if (motor.GetState(_clock.UtcNow).Movement == ShutterMovement.Stopped)
            {
                return;
            }

            motor.Stop(_clock.UtcNow);
            SignalState(motor);
        }

        private void SignalState(SimulatedMotor motor)
        {
            if (!motor.IsReachable)
            {
                return;
            }

            StateChanged?.Invoke(this, new ShutterStateChangedEventArgs(motor.Id, motor.GetState(_clock.UtcNow)));
        }

        private SimulatedMotor FindReachableMotor(ShutterId id)
        {
            SimulatedMotor motor = FindMotor(id);

            if (!motor.IsReachable)
            {
                throw new ShutterCommandException(ErrorCode.ShutterUnreachable, id);
            }

            return motor;
        }

        private SimulatedMotor FindMotor(ShutterId id)
        {
            foreach (SimulatedMotor motor in _motors)
            {
                if (motor.Id.Equals(id))
                {
                    return motor;
                }
            }

            throw new ShutterCommandException(ErrorCode.ShutterUnreachable, id);
        }
    }
}
