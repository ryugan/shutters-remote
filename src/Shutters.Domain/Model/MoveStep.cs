using System;

namespace Shutters.Domain.Model
{
    /// <summary>How much to raise or lower a shutter from where it is, from 1 to 100.</summary>
    public sealed class MoveStep
    {
        public const int MinPercent = 1;
        public const int MaxPercent = 100;

        public MoveStep(int percent)
        {
            if (percent < MinPercent || percent > MaxPercent)
            {
                throw new ArgumentOutOfRangeException(nameof(percent));
            }

            Percent = percent;
        }

        public int Percent { get; }
    }
}
