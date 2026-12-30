using System;

namespace Shutters.Domain.Model
{
    /// <summary>How much to raise or lower a shutter from where it is. Above 100, it is a full travel.</summary>
    public sealed class MoveStep
    {
        public const int MinPercent = 1;
        private const int FullTravel = 100;

        public MoveStep(int percent)
        {
            if (percent < MinPercent)
            {
                throw new ArgumentOutOfRangeException(nameof(percent));
            }

            Percent = percent > FullTravel ? FullTravel : percent;
        }

        public int Percent { get; }
    }
}
