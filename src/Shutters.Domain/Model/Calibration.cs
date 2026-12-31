using System;

namespace Shutters.Domain.Model
{
    /// <summary>Converts between the real opening and the motor position, by interpolation between measured points.</summary>
    public sealed class Calibration
    {
        public static readonly Calibration Neutral = new([]);

        private readonly int[] _actual;
        private readonly int[] _motor;

        public Calibration(CalibrationPoint[] measuredPoints)
        {
            if (measuredPoints == null)
            {
                throw new ArgumentNullException(nameof(measuredPoints));
            }

            int lastIndex = measuredPoints.Length + 1;
            _actual = new int[lastIndex + 1];
            _motor = new int[lastIndex + 1];
            _actual[lastIndex] = Position.MaxPercent;
            _motor[lastIndex] = Position.MaxPercent;

            for (int i = 0; i < measuredPoints.Length; i++)
            {
                _actual[i + 1] = measuredPoints[i].Actual.Percent;
                _motor[i + 1] = measuredPoints[i].Motor.Percent;
            }

            CheckIncreasing(_actual);
            CheckIncreasing(_motor);
        }

        public Position ToMotor(Position actual)
        {
            return Interpolate(actual, _actual, _motor);
        }

        public Position ToActual(Position motor)
        {
            return Interpolate(motor, _motor, _actual);
        }

        private static void CheckIncreasing(int[] values)
        {
            for (int i = 1; i < values.Length; i++)
            {
                if (values[i] <= values[i - 1])
                {
                    throw new ArgumentException("Les points de calibration doivent être strictement croissants.");
                }
            }
        }

        private static Position Interpolate(Position position, int[] from, int[] to)
        {
            // No measured point: both positions are the same.
            if (from.Length == 2)
            {
                return position;
            }

            int percent = position.Percent;
            int upper = 1;

            while (percent > from[upper])
            {
                upper++;
            }

            int fromWidth = from[upper] - from[upper - 1];
            int toWidth = to[upper] - to[upper - 1];
            int offset = percent - from[upper - 1];

            // Integer rounding to the nearest percent.
            return new Position(to[upper - 1] + (((2 * offset * toWidth) + fromWidth) / (2 * fromWidth)));
        }
    }
}
