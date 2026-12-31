using System;

namespace Shutters.Domain.Model
{
    /// <summary>Zigbee IEEE address. The short address can change and is never an identity.</summary>
    public sealed class DeviceId
    {
        private const string Prefix = "0x";
        private const string HexadecimalDigits = "0123456789ABCDEF";
        private const int DigitCount = 16;
        private const int BitsPerDigit = 4;

        // Kept: it is written in every order.
        private string? _digits;

        public DeviceId(ulong ieeeAddress)
        {
            if (ieeeAddress == 0)
            {
                throw new ArgumentException("L'adresse de l'appareil ne peut pas être nulle.");
            }

            IeeeAddress = ieeeAddress;
        }

        public ulong IeeeAddress { get; }

        /// <summary>The sixteen upper case hexadecimal digits, without "0x".</summary>
        public string Digits => _digits ??= WriteDigits();

        public static bool TryParse(string? text, out DeviceId? id)
        {
            if (text == null || !text.StartsWith(Prefix))
            {
                id = null;
                return false;
            }

            return TryParseDigits(text, Prefix.Length, out id);
        }

        /// <summary>Reads the sixteen digits that end the text, from this place.</summary>
        public static bool TryParseDigits(string text, int start, out DeviceId? id)
        {
            id = null;

            int end = start + DigitCount;

            if (text.Length != end)
            {
                return false;
            }

            ulong address = 0;

            for (int i = start; i < end; i++)
            {
                int value = ReadDigit(text[i]);

                if (value < 0)
                {
                    return false;
                }

                address = (address << BitsPerDigit) | (uint)value;
            }

            if (address == 0)
            {
                return false;
            }

            id = new DeviceId(address);
            return true;
        }

        public override bool Equals(object? obj)
        {
            return obj is DeviceId other && other.IeeeAddress == IeeeAddress;
        }

        public override int GetHashCode()
        {
            return (int)IeeeAddress ^ (int)(IeeeAddress >> 32);
        }

        public override string ToString()
        {
            return Prefix + Digits;
        }

        /// <summary>Returns -1 when it is not a hexadecimal digit.</summary>
        private static int ReadDigit(char digit)
        {
            if (digit >= '0' && digit <= '9')
            {
                return digit - '0';
            }

            if (digit >= 'A' && digit <= 'F')
            {
                return digit - 'A' + 10;
            }

            return digit >= 'a' && digit <= 'f' ? digit - 'a' + 10 : -1;
        }

        private string WriteDigits()
        {
            char[] digits = new char[DigitCount];
            ulong remaining = IeeeAddress;

            for (int i = DigitCount - 1; i >= 0; i--)
            {
                digits[i] = HexadecimalDigits[(int)(remaining & 0xF)];
                remaining >>= BitsPerDigit;
            }

            return new string(digits);
        }
    }
}
