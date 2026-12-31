namespace Shutters.Domain.Model
{
    /// <summary>
    /// A shutter: 0 is closed and 100 is open. Something can hold it, and its motor position is not always its real
    /// opening.
    /// </summary>
    public sealed class Shutter : Device
    {
        public Shutter(
            DeviceId id,
            string name,
            string description = "",
            Position? favoritePosition = null,
            Calibration? calibration = null)
            : base(id, name, description, favoritePosition)
        {
            Calibration = calibration ?? Calibration.Neutral;
        }

        public Calibration Calibration { get; }

        public override Position ToActual(Position devicePosition)
        {
            return Calibration.ToActual(devicePosition);
        }

        public override Position ToDevice(Position actualPosition)
        {
            return Calibration.ToMotor(actualPosition);
        }
    }
}
