using System.Collections;

namespace Shutters.Infrastructure.Dto
{
    /// <summary>One entry of the configuration file, as written, before any check. Null means absent.</summary>
    internal sealed class DeviceEntryDto
    {
        public DeviceEntryDto(Hashtable fields)
        {
            Address = fields["address"] as string;
            Name = fields["name"] as string;
            Description = fields["description"];
            HasDescription = fields.Contains("description");
            FavoritePosition = fields["favoritePosition"];
            HasFavoritePosition = fields.Contains("favoritePosition");
            Type = fields["type"];
            HasType = fields.Contains("type");
        }

        public string? Address { get; }

        public string? Name { get; }

        public object? Description { get; }

        public bool HasDescription { get; }

        public object? FavoritePosition { get; }

        public bool HasFavoritePosition { get; }

        public object? Type { get; }

        public bool HasType { get; }
    }
}
