using System;

namespace Shutters.Domain.Model
{
    /// <summary>
    /// What every device has in common: an address, a name, and an opening from 0 to 100. One class per type adds the
    /// rest. A device that takes other orders than a position does not belong here. The position is never stored: the
    /// device owns it.
    /// </summary>
    public abstract class Device
    {
        protected Device(DeviceId id, string name, string description, Position? favoritePosition)
        {
            if (name == null || name.Trim().Length == 0)
            {
                throw new ArgumentException("Le nom de l'appareil est vide.");
            }

            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name;
            Description = description;
            FavoritePosition = favoritePosition;
        }

        public DeviceId Id { get; }

        public string Name { get; }

        public string Description { get; }

        public Position? FavoritePosition { get; }

        /// <summary>From what the device says to what a person sees.</summary>
        public virtual Position ToActual(Position devicePosition)
        {
            return devicePosition;
        }

        /// <summary>From what a person asks for to what the device receives.</summary>
        public virtual Position ToDevice(Position actualPosition)
        {
            return actualPosition;
        }
    }
}
