using System;

namespace Shutters.Domain.Model
{
    /// <summary>Opening percentage: 0 is closed, 100 is open.</summary>
    public sealed class Position
    {
        public const int MinPercent = 0;
        public const int MaxPercent = 100;

        public static readonly Position Closed = new Position(MinPercent);
        public static readonly Position Open = new Position(MaxPercent);

        public Position(int percent)
        {
            if (percent < MinPercent || percent > MaxPercent)
            {
                throw new ArgumentOutOfRangeException(nameof(percent));
            }

            Percent = percent;
        }

        public int Percent { get; }

        /// <summary>For what a person asks: below 0 is closed, above 100 is open.</summary>
        public static Position FromRequest(int percent)
        {
            if (percent < MinPercent)
            {
                return Closed;
            }

            return percent > MaxPercent ? Open : new Position(percent);
        }

        /// <summary>Stops at fully open.</summary>
        public Position Raise(MoveStep step)
        {
            return FromRequest(Percent + step.Percent);
        }

        /// <summary>Stops at fully closed.</summary>
        public Position Lower(MoveStep step)
        {
            return FromRequest(Percent - step.Percent);
        }

        public override bool Equals(object? obj)
        {
            return obj is Position other && other.Percent == Percent;
        }

        public override int GetHashCode()
        {
            return Percent;
        }

        public override string ToString()
        {
            return Percent.ToString() + " %";
        }
    }
}
