using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Types of Alexa.ErrorResponse. In a smart home skill, Alexa builds its sentence from the type and never says
    /// the text sent with it.
    /// </summary>
    public static class AlexaErrorType
    {
        public static string FromCode(ErrorCode code)
        {
            switch (code)
            {
                case ErrorCode.ShutterUnreachable:
                    return "ENDPOINT_UNREACHABLE";
                case ErrorCode.NetworkUnavailable:
                case ErrorCode.ModuleUnreachable:
                case ErrorCode.NoShutterReachable:
                    return "BRIDGE_UNREACHABLE";
                case ErrorCode.ShutterFault:
                    return "HARDWARE_MALFUNCTION";
                case ErrorCode.ShutterNotSupported:
                    return "INVALID_DIRECTIVE";
                case ErrorCode.NoFavoritePosition:
                    return "INVALID_VALUE";
                case ErrorCode.PositionUnknown:
                    return "NOT_CALIBRATED";
                case ErrorCode.ShutterNotFound:
                case ErrorCode.GroupNotFound:
                case ErrorCode.ScenarioNotFound:
                    return "NO_SUCH_ENDPOINT";
                default:
                    return "INTERNAL_ERROR";
            }
        }
    }
}
