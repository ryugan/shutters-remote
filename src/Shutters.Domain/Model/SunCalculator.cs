using System;

namespace Shutters.Domain.Model
{
    /// <summary>
    /// Times of the sun, with the equations of the NOAA solar calculator (Jean Meeus, Astronomical Algorithms). The
    /// shorter NOAA formula is up to 4 minutes away in Paris.
    /// </summary>
    public static class SunCalculator
    {
        private const double MinutesInDay = 1440;
        private const double DaysInCentury = 36525;

        // Angle from the vertical. At sunrise, the air bends the light and the top of the sun counts.
        private const double HorizonAngle = 90.833;
        private const double DarkAngle = 96;

        /// <summary>
        /// Rounded to the minute, in UTC. False when it does not happen this day, near the poles.
        /// </summary>
        public static bool TryFind(DateTime day, Location location, SunEvent sunEvent, out DateTime utc)
        {
            bool isMorning = sunEvent == SunEvent.Dawn || sunEvent == SunEvent.Sunrise;
            double angle = sunEvent == SunEvent.Dawn || sunEvent == SunEvent.Dusk ? DarkAngle : HorizonAngle;
            double daysSince2000 = (day.Date - new DateTime(2000, 1, 1)).TotalDays - 0.5;
            double minutes = MinutesInDay / 2;
            utc = day.Date;

            // The sun moves during the day: the second pass starts from the time found by the first one.
            for (int i = 0; i < 2; i++)
            {
                double century = (daysSince2000 + (minutes / MinutesInDay)) / DaysInCentury;

                if (!TryFindMinutes(century, location, angle, isMorning, out minutes))
                {
                    return false;
                }
            }

            utc = day.Date.AddMinutes((int)Math.Floor(minutes + 0.5));
            return true;
        }

        private static bool TryFindMinutes(double century, Location location, double angle, bool isMorning, out double minutes)
        {
            double meanLongitude = ToRadians((280.46646 + (century * (36000.76983 + (century * 0.0003032)))) % 360);
            double anomaly = ToRadians((357.52911 + (century * (35999.05029 - (0.0001537 * century)))) % 360);
            double eccentricity = 0.016708634 - (century * (0.000042037 + (0.0000001267 * century)));
            double center = (Math.Sin(anomaly) * (1.914602 - (century * (0.004817 + (0.000014 * century)))))
                + (Math.Sin(2 * anomaly) * (0.019993 - (0.000101 * century)))
                + (Math.Sin(3 * anomaly) * 0.000289);
            double moonNode = ToRadians((125.04 - (1934.136 * century)) % 360);
            double sunLongitude = meanLongitude + ToRadians(center - 0.00569 - (0.00478 * Math.Sin(moonNode)));
            double tilt = ToRadians(23.439291 - (century * 0.013004) + (0.00256 * Math.Cos(moonNode)));
            double declination = Math.Asin(Math.Sin(tilt) * Math.Sin(sunLongitude));

            // How far noon on the sundial is from noon on the clock.
            double tangent = Math.Tan(tilt / 2);
            double y = tangent * tangent;
            double sundialMinutes = 4 * ToDegrees(
                (y * Math.Sin(2 * meanLongitude))
                - (2 * eccentricity * Math.Sin(anomaly))
                + (4 * eccentricity * y * Math.Sin(anomaly) * Math.Cos(2 * meanLongitude))
                - (0.5 * y * y * Math.Sin(4 * meanLongitude))
                - (1.25 * eccentricity * eccentricity * Math.Sin(2 * anomaly)));

            double latitude = ToRadians(location.Latitude);
            double cosine = (Math.Cos(ToRadians(angle)) / (Math.Cos(latitude) * Math.Cos(declination)))
                - (Math.Tan(latitude) * Math.Tan(declination));
            minutes = 0;

            if (!(cosine >= -1 && cosine <= 1))
            {
                return false;
            }

            double halfDay = ToDegrees(Math.Acos(cosine));
            minutes = (MinutesInDay / 2) - (4 * (location.Longitude + (isMorning ? halfDay : -halfDay))) - sundialMinutes;
            return true;
        }

        private static double ToRadians(double degrees)
        {
            return degrees * Math.PI / 180;
        }

        private static double ToDegrees(double radians)
        {
            return radians * 180 / Math.PI;
        }
    }
}
