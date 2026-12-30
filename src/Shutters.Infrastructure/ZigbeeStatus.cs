using Shutters.Domain.Model;

namespace Shutters.Infrastructure
{
    /// <summary>
    /// Statuses that a shutter answers to an order (Zigbee Cluster Library). Other Zigbee layers reuse the same
    /// numbers with another meaning: only pass the status of an answer to an order or to a reading.
    /// </summary>
    public static class ZigbeeStatus
    {
        private const int Success = 0x00;
        private const int UnsupportedCommand = 0x81;
        private const int UnsupportedGeneralCommand = 0x82;
        private const int UnsupportedManufacturerClusterCommand = 0x83;
        private const int UnsupportedManufacturerGeneralCommand = 0x84;
        private const int UnsupportedAttribute = 0x86;
        private const int Timeout = 0x94;
        private const int NotificationPending = 0x9A;
        private const int HardwareFailure = 0xC0;
        private const int SoftwareFailure = 0xC1;
        private const int CalibrationError = 0xC2;
        private const int UnsupportedCluster = 0xC3;
        private const int LimitReached = 0xC4;

        public static bool IsSuccess(int status)
        {
            return status == Success || status == NotificationPending || status == LimitReached;
        }

        /// <summary>Only for a status that is not a success.</summary>
        public static ErrorCode ToErrorCode(int status)
        {
            switch (status)
            {
                case Timeout:
                    return ErrorCode.ShutterUnreachable;
                case UnsupportedCommand:
                case UnsupportedGeneralCommand:
                case UnsupportedManufacturerClusterCommand:
                case UnsupportedManufacturerGeneralCommand:
                case UnsupportedAttribute:
                case UnsupportedCluster:
                    return ErrorCode.ShutterNotSupported;
                case HardwareFailure:
                case SoftwareFailure:
                case CalibrationError:
                    return ErrorCode.ShutterFault;
                default:
                    return ErrorCode.ShutterRefused;
            }
        }
    }
}
