using System;

namespace Shutters.Domain.Model
{
    /// <summary>Configuration of one shutter. Its position is never stored here: the motor owns it.</summary>
    public sealed class Shutter
    {
        public Shutter(
            ShutterId id,
            string name,
            string description = "",
            Position? favoritePosition = null,
            Calibration? calibration = null)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom du volet est vide.");
            }

            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name;
            Description = description;
            FavoritePosition = favoritePosition;
            Calibration = calibration ?? Calibration.Neutral;
        }

        public ShutterId Id { get; }

        public string Name { get; }

        public string Description { get; }

        public Position? FavoritePosition { get; }

        public Calibration Calibration { get; }
    }
}
