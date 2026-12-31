using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Reads the fields of a frame. Anything the protocol does not describe is refused.</summary>
    internal static class ZigbeeModuleFields
    {
        public const string NoNetwork = "-";

        private const int MaxRequestNumber = 255;
        private const string Unknown = "?";

        public static bool TryReadRequestNumber(string text, out int number)
        {
            return TryReadNumber(text, out number) && number >= 1 && number <= MaxRequestNumber;
        }

        public static bool TryReadAddress(string text, out DeviceId? id)
        {
            return DeviceId.TryParseDigits(text, 0, out id);
        }

        public static bool IsNetwork(string text)
        {
            return text == NoNetwork || TryReadAddress(text, out DeviceId? _);
        }

        public static bool TryReadState(string position, string movement, out DeviceState? state)
        {
            state = null;

            if (!TryReadMovement(movement, out DeviceMovement readMovement))
            {
                return false;
            }

            if (position == Unknown)
            {
                state = DeviceState.WithUnknownPosition(readMovement);
                return true;
            }

            if (!TryReadNumber(position, out int percent) || percent > Position.MaxPercent)
            {
                return false;
            }

            state = DeviceState.At(new Position(percent), readMovement);
            return true;
        }

        public static ErrorCode ReadError(string[] fields)
        {
            switch (fields[2])
            {
                case "UNREACH":
                    return ErrorCode.DeviceUnreachable;
                case "NONET":
                    return ErrorCode.NetworkUnavailable;
                case "REFUSED":
                    return fields.Length > 3 && TryReadHexadecimalByte(fields[3], out int status)
                        ? ZigbeeStatus.ToErrorCode(status)
                        : ErrorCode.DeviceRefused;
                default:
                    return ErrorCode.Unexpected;
            }
        }

        private static bool TryReadMovement(string text, out DeviceMovement movement)
        {
            movement = DeviceMovement.Unknown;

            switch (text)
            {
                case "O":
                    movement = DeviceMovement.Opening;
                    return true;
                case "C":
                    movement = DeviceMovement.Closing;
                    return true;
                case "S":
                    movement = DeviceMovement.Stopped;
                    return true;
                default:
                    return text == Unknown;
            }
        }

        /// <summary>One to three digits, without a sign.</summary>
        public static bool TryReadNumber(string text, out int number)
        {
            number = 0;

            if (text.Length == 0 || text.Length > 3)
            {
                return false;
            }

            foreach (char digit in text)
            {
                if (digit < '0' || digit > '9')
                {
                    return false;
                }

                number = (number * 10) + digit - '0';
            }

            return true;
        }

        private static bool TryReadHexadecimalByte(string text, out int value)
        {
            const string Digits = "0123456789ABCDEF";
            value = 0;

            if (text.Length != 2)
            {
                return false;
            }

            int high = Digits.IndexOf(text[0]);
            int low = Digits.IndexOf(text[1]);
            value = (high * 16) + low;

            return high >= 0 && low >= 0;
        }
    }
}
