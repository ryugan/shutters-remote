namespace Shutters.Domain.Model
{
    /// <summary>A device seen on the network, whether the configuration knows it or not.</summary>
    public class FoundDevice
    {
        public FoundDevice(DeviceId id, string type)
        {
            Id = id;
            Type = type;
        }

        public DeviceId Id { get; }

        /// <summary>As written in the configuration, "shutter" or "light", or "other" when this version does not drive it.</summary>
        public string Type { get; }
    }
}
