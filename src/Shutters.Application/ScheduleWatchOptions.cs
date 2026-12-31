namespace Shutters.Application
{
    public sealed class ScheduleWatchOptions
    {
        public ScheduleWatchOptions(int period = 20000)
        {
            Period = period;
        }

        /// <summary>Milliseconds between two checks. A departure can be late by that much, never missed.</summary>
        public int Period { get; }
    }
}
