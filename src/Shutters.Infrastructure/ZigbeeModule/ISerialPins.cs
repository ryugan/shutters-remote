namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Connects a serial port to pins of the chip.</summary>
    public interface ISerialPins
    {
        /// <summary>To be called before the port is opened. Throws when the chip refuses.</summary>
        void Assign(SerialLinkOptions options);
    }
}
