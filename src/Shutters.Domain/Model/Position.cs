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
