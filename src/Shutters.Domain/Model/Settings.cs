using System;

namespace Shutters.Domain.Model
{
    /// <summary>General settings of the box.</summary>
    public sealed class Settings
    {
        public Settings(Language language, HouseTimeZone timeZone)
        {
            Language = language;
            TimeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
        }

        public Language Language { get; }

        /// <summary>Only used to read and show the schedules: the device itself counts in UTC.</summary>
        public HouseTimeZone TimeZone { get; }
    }
}
