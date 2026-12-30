using System;

namespace Shutters.Domain.Model
{
    /// <summary>Zigbee IEEE address. The short address can change and is never an identity.</summary>
    public sealed class ShutterId
    {
        private const string Prefix = "0x";
        private const string HexadecimalDigits = "0123456789ABCDEF";
        private const int DigitCount = 16;
        private const int BitsPerDigit = 4;

        public ShutterId(ulong ieeeAddress)
        {
            if (ieeeAddress == 0)
            {
                throw new ArgumentException("L'adresse du volet ne peut pas être nulle.");
            }

            IeeeAddress = ieeeAddress;
        }

        public ulong IeeeAddress { get; }

        public static bool TryParse(string? text, out ShutterId? id)
        {
            id = null;

            if (text == null || text.Length != Prefix.Length + DigitCount || !text.StartsWith(Prefix))
            {
                return false;
            }

            ulong address = 0;
            string digits = text.Substring(Prefix.Length).ToUpper();

            foreach (char digit in digits)
            {
                int value = HexadecimalDigits.IndexOf(digit);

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

            id = new ShutterId(address);
            return true;
        }

        public override bool Equals(object? obj)
        {
            return obj is ShutterId other && other.IeeeAddress == IeeeAddress;
        }

        public override int GetHashCode()
        {
            return (int)IeeeAddress ^ (int)(IeeeAddress >> 32);
        }

        public override string ToString()
        {
            char[] digits = new char[DigitCount];
            ulong remaining = IeeeAddress;

            for (int i = DigitCount - 1; i >= 0; i--)
            {
                digits[i] = HexadecimalDigits[(int)(remaining & 0xF)];
                remaining >>= BitsPerDigit;
            }

            return Prefix + new string(digits);
        }
    }
}
