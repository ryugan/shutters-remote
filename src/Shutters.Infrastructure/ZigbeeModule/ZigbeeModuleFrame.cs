using System;
using System.Text;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>One line of the dialogue with the Zigbee module: "$content*CRC", then a line feed.</summary>
    public static class ZigbeeModuleFrame
    {
        public const char Start = '$';
        public const char CrcSeparator = '*';
        public const char End = '\n';
        public const int MaxLength = 64;

        public const int CrcLength = 4;

        private const int CrcBits = 16;

        // What each byte does to the CRC, computed once.
        private static readonly int[] CrcTable = CreateCrcTable();

        /// <summary>The bytes to send.</summary>
        /// <param name="content">In ASCII, as the protocol says.</param>
        public static byte[] Encode(string content)
        {
            byte[] contentBytes = Encoding.UTF8.GetBytes(content);
            int length = contentBytes.Length;
            byte[] frame = new byte[length + CrcLength + 3];

            frame[0] = (byte)Start;
            Array.Copy(contentBytes, 0, frame, 1, length);
            frame[length + 1] = (byte)CrcSeparator;
            int crc = ComputeCrc(contentBytes, length);

            for (int i = 0; i < CrcLength; i++)
            {
                frame[length + 2 + i] = GetCrcDigit(crc, i);
            }

            frame[frame.Length - 1] = (byte)End;

            return frame;
        }

        /// <summary>CRC-16/CCITT-FALSE of the first bytes.</summary>
        public static int ComputeCrc(byte[] bytes, int length)
        {
            int crc = 0xFFFF;

            for (int i = 0; i < length; i++)
            {
                crc = ((crc << 8) & 0xFFFF) ^ CrcTable[(crc >> 8) ^ bytes[i]];
            }

            return crc;
        }

        /// <summary>One of the four upper case hexadecimal digits of a CRC, the first one being 0.</summary>
        public static byte GetCrcDigit(int crc, int index)
        {
            int value = (crc >> (CrcBits - 4 - (4 * index))) & 0xF;

            return (byte)(value < 10 ? '0' + value : 'A' + value - 10);
        }

        private static int[] CreateCrcTable()
        {
            int[] table = new int[256];

            for (int value = 0; value < table.Length; value++)
            {
                int crc = value << 8;

                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
                }

                table[value] = crc & 0xFFFF;
            }

            return table;
        }
    }
}
