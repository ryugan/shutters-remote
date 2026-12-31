namespace Shutters.Domain.Model
{
    /// <summary>Why something failed, in terms a person can act on.</summary>
    public enum ErrorCode
    {
        Unexpected,
        DeviceUnreachable,
        DeviceRefused,
        DeviceNotSupported,
        DeviceFault,
        NetworkUnavailable,
        ModuleUnreachable,
        NoDeviceReachable,
        PositionUnknown,
        NoFavoritePosition,
        DeviceNotFound,
        GroupNotFound,
        ScenarioNotFound,
    }
}
