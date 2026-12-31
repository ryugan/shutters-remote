using System;

namespace Shutters.Domain.Model
{
    /// <summary>Where the house is, in degrees. Private: never shown nor logged.</summary>
    public sealed class Location
    {
        public Location(double latitude, double longitude)
        {
            if (!IsValid(latitude, longitude))
            {
                throw new ArgumentOutOfRangeException(nameof(latitude));
            }

            Latitude = latitude;
            Longitude = longitude;
        }

        /// <summary>Positive in the north.</summary>
        public double Latitude { get; }

        /// <summary>Positive in the east.</summary>
        public double Longitude { get; }

        public static bool IsValid(double latitude, double longitude)
        {
            return latitude >= -90 && latitude <= 90 && longitude >= -180 && longitude <= 180;
        }
    }
}
