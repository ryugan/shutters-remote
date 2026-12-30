using System;

namespace Shutters.Domain.Model
{
    /// <summary>A measured pair: the real opening obtained for a given motor position.</summary>
    public sealed class CalibrationPoint
    {
        public CalibrationPoint(Position actual, Position motor)
        {
            Actual = actual ?? throw new ArgumentNullException(nameof(actual));
            Motor = motor ?? throw new ArgumentNullException(nameof(motor));
        }

        public Position Actual { get; }

        public Position Motor { get; }
    }
}
