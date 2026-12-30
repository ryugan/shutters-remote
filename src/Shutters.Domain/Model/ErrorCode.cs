namespace Shutters.Domain.Model
{
    /// <summary>Why something failed, in terms a person can act on.</summary>
    public enum ErrorCode
    {
        Unexpected,
        ShutterUnreachable,
        ShutterRefused,
        ShutterNotSupported,
        ShutterFault,
        NetworkUnavailable,
        ModuleUnreachable,
        NoShutterReachable,
        PositionUnknown,
        NoFavoritePosition,
        ShutterNotFound,
        GroupNotFound,
        ScenarioNotFound,
    }
}
