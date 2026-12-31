namespace Shutters.Domain.Model
{
    /// <summary>A light: 0 is off and 100 is full brightness. Its color is not handled.</summary>
    public sealed class Light : Device
    {
        public Light(DeviceId id, string name, string description = "", Position? favoritePosition = null)
            : base(id, name, description, favoritePosition)
        {
        }
    }
}
