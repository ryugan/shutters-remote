using System;

namespace Shutters.Domain.Model
{
    /// <summary>
    /// What an order should lead to, to compare with what the shutter does. When in doubt nothing is wrong: a missed
    /// alert is better than a false one.
    /// </summary>
    public sealed class ShutterMove
    {
        // To be set with real shutters.
        private const int Tolerance = 5;
        private const int MaxSeconds = 180;

        private readonly Position? _start;
        private readonly DateTime _orderedAt;

        /// <param name="start">Null when the position was not known.</param>
        public ShutterMove(Position? start, Position target, DateTime orderedAt)
        {
            _start = start;
            Target = target ?? throw new ArgumentNullException(nameof(target));
            _orderedAt = orderedAt;
        }

        public Position Target { get; }

        public bool HasLasted(int seconds, DateTime now)
        {
            return (now - _orderedAt).TotalSeconds >= seconds;
        }

        public ShutterMoveResult Check(ShutterState state, DateTime now)
        {
            double seconds = (now - _orderedAt).TotalSeconds;

            if (seconds < 0 || seconds > MaxSeconds)
            {
                return ShutterMoveResult.Abandoned;
            }

            if (!state.HasKnownPosition)
            {
                return ShutterMoveResult.InProgress;
            }

            // Positive when the shutter is above.
            int aboveTarget = state.Position.Percent - Target.Percent;

            switch (state.Movement)
            {
                case ShutterMovement.Opening:
                    return aboveTarget > Tolerance ? ShutterMoveResult.Abandoned : ShutterMoveResult.InProgress;
                case ShutterMovement.Closing:
                    return aboveTarget < -Tolerance ? ShutterMoveResult.Abandoned : ShutterMoveResult.InProgress;
                case ShutterMovement.Stopped:
                    return CheckStopped(state.Position.Percent, aboveTarget);
                default:
                    return ShutterMoveResult.InProgress;
            }
        }

        private ShutterMoveResult CheckStopped(int percent, int aboveTarget)
        {
            if (aboveTarget >= -Tolerance && aboveTarget <= Tolerance)
            {
                return ShutterMoveResult.Arrived;
            }

            if (_start == null)
            {
                return ShutterMoveResult.StoppedEarly;
            }

            int aboveStart = percent - _start.Percent;

            if (aboveStart >= -Tolerance && aboveStart <= Tolerance)
            {
                return ShutterMoveResult.NeverMoved;
            }

            // Between the start and the target: above one and below the other.
            return aboveStart > 0 != aboveTarget > 0 ? ShutterMoveResult.StoppedEarly : ShutterMoveResult.Abandoned;
        }
    }
}
