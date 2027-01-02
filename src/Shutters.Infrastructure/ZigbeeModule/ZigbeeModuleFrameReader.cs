using System.Text;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Finds the frames in the received bytes. Used by one thread only.</summary>
    public class ZigbeeModuleFrameReader
    {
        private const byte CarriageReturn = 0x0D;
        private const byte FirstPrintable = 0x20;
        private const byte LastPrintable = 0x7E;

        // From "$", excluded, to the end of the line, excluded.
        private readonly byte[] _line = new byte[ZigbeeModuleFrame.MaxLength - 2];
        private int _length;
        private bool _isInFrame;
        private bool _isDamaged;

        /// <summary>Frames dropped because they were damaged or too long.</summary>
        public int IgnoredCount { get; private set; }

        /// <summary>
        /// Returns the content of a frame when this byte completes a correct one, otherwise null. The last digit of the
        /// CRC completes it: the end of the line can stay in the serial port, see <see cref="SerialByteLink"/>.
        /// </summary>
        public string? Add(byte received)
        {
            if (received == ZigbeeModuleFrame.Start)
            {
                _isInFrame = true;
                _isDamaged = false;
                _length = 0;
                return null;
            }

            if (!_isInFrame)
            {
                return null;
            }

            if (received == ZigbeeModuleFrame.End)
            {
                return EndFrame();
            }

            if (received == CarriageReturn)
            {
                return null;
            }

            if (_length == _line.Length || received < FirstPrintable || received > LastPrintable)
            {
                _isDamaged = true;
                return null;
            }

            _line[_length++] = received;
            int separator = _length - ZigbeeModuleFrame.CrcLength - 1;

            return !_isDamaged && separator >= 0 && _line[separator] == ZigbeeModuleFrame.CrcSeparator ? EndFrame() : null;
        }

        private string? EndFrame()
        {
            _isInFrame = false;
            string? content = _isDamaged ? null : GetContent();

            if (content == null)
            {
                IgnoredCount++;
            }

            return content;
        }

        private string? GetContent()
        {
            int contentLength = _length - ZigbeeModuleFrame.CrcLength - 1;

            if (contentLength <= 0 || _line[contentLength] != ZigbeeModuleFrame.CrcSeparator)
            {
                return null;
            }

            int crc = ZigbeeModuleFrame.ComputeCrc(_line, contentLength);

            for (int i = 0; i < ZigbeeModuleFrame.CrcLength; i++)
            {
                if (_line[contentLength + 1 + i] != ZigbeeModuleFrame.GetCrcDigit(crc, i))
                {
                    return null;
                }
            }

            return Encoding.UTF8.GetString(_line, 0, contentLength);
        }
    }
}
