using System;

namespace Shutters.Application.Dto
{
    public sealed class NextDepartureDto
    {
        public NextDepartureDto(string scheduleName, DateTime localTime)
        {
            ScheduleName = scheduleName;
            LocalTime = localTime;
        }

        public string ScheduleName { get; }

        /// <summary>On the clock of the house.</summary>
        public DateTime LocalTime { get; }
    }
}
