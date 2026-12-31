using System;

namespace Shutters.Domain.Model
{
    /// <summary>General settings of the box.</summary>
    public sealed class Settings
    {
        public Settings(Language language, HouseTimeZone timeZone, Location? location = null)
        {
            Language = language;
            TimeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
            Location = location;
        }

        public Language Language { get; }

        /// <summary>Only used to read and show the schedules: the device itself counts in UTC.</summary>
        public HouseTimeZone TimeZone { get; }

        /// <summary>Null when it is not given: the schedules that follow the sun are then refused.</summary>
        public Location? Location { get; }
    }
}
