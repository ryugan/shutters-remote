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

        public static string Encode(string content)
        {
            return Start.ToString() + content + CrcSeparator.ToString() + ComputeCrc(content) + End.ToString();
        }

        /// <summary>CRC-16/CCITT-FALSE, in four upper case hexadecimal digits.</summary>
        public static string ComputeCrc(string content)
        {
            int crc = 0xFFFF;

            foreach (byte value in Encoding.UTF8.GetBytes(content))
            {
                crc ^= value << 8;

                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
                    crc &= 0xFFFF;
                }
            }

            return crc.ToString("X4");
        }
    }
}
