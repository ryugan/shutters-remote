namespace Shutters.Application
{
    /// <summary>To be set with real shutters: the silence must last longer than a full travel.</summary>
    public sealed class MoveWatchOptions
    {
        public MoveWatchOptions(int silenceSeconds = 60, int period = 5000)
        {
            SilenceSeconds = silenceSeconds;
            Period = period;
        }

        /// <summary>Time given to a shutter to reach its position before it is asked.</summary>
        public int SilenceSeconds { get; }

        /// <summary>Milliseconds between two checks.</summary>
        public int Period { get; }
    }
}
