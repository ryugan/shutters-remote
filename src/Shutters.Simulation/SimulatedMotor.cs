using System;
using Shutters.Domain.Model;

namespace Shutters.Simulation
{
    /// <summary>One motor. Its position is measured in ticks of travel and rounded only when read.</summary>
    internal sealed class SimulatedMotor
    {
        private readonly long _fullTravelTicks;
        private long _startTicks;
        private long _targetTicks;
        private DateTime _startedAt;
        private bool _endIsPending;

        public SimulatedMotor(ShutterId id, Position initialPosition, TimeSpan fullTravelTime)
        {
            Id = id;
            _fullTravelTicks = fullTravelTime.Ticks;
            _startTicks = ToTicks(initialPosition);
            _targetTicks = _startTicks;
        }

        public ShutterId Id { get; }

        public bool IsReachable { get; set; } = true;

        public void MoveTo(Position target, DateTime now)
        {
            _startTicks = GetTicks(now);
            _targetTicks = ToTicks(target);
            _startedAt = now;
            _endIsPending = true;
        }

        public void Stop(DateTime now)
        {
            _startTicks = GetTicks(now);
            _targetTicks = _startTicks;
            _endIsPending = false;
        }

        /// <summary>Returns true once for each finished move.</summary>
        public bool TryFinishMove(DateTime now)
        {
            if (!_endIsPending || GetTicks(now) != _targetTicks)
            {
                return false;
            }

            _endIsPending = false;
            return true;
        }

        public ShutterState GetState(DateTime now)
        {
            long ticks = GetTicks(now);
            int percent = (int)(((2 * ticks * Position.MaxPercent) + _fullTravelTicks) / (2 * _fullTravelTicks));

            return ShutterState.At(new Position(percent), GetMovement(ticks));
        }

        private ShutterMovement GetMovement(long ticks)
        {
            if (ticks == _targetTicks)
            {
                return ShutterMovement.Stopped;
            }

            return ticks < _targetTicks ? ShutterMovement.Opening : ShutterMovement.Closing;
        }

        private long GetTicks(DateTime now)
        {
            long elapsed = now.Ticks - _startedAt.Ticks;

            if (elapsed < 0)
            {
                elapsed = 0;
            }

            if (_targetTicks >= _startTicks)
            {
                return elapsed >= _targetTicks - _startTicks ? _targetTicks : _startTicks + elapsed;
            }

            return elapsed >= _startTicks - _targetTicks ? _targetTicks : _startTicks - elapsed;
        }

        private long ToTicks(Position position)
        {
            return _fullTravelTicks * position.Percent / Position.MaxPercent;
        }
    }
}
