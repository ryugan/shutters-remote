namespace Shutters.Infrastructure.H2
{
    /// <summary>Finds the frames in the received bytes. Used by one thread only.</summary>
    public class H2FrameReader
    {
        private const int CrcLength = 4;
        private const byte CarriageReturn = 0x0D;
        private const byte FirstPrintable = 0x20;
        private const byte LastPrintable = 0x7E;

        // From "$", excluded, to the end of the line, excluded.
        private readonly char[] _line = new char[H2Frame.MaxLength - 2];
        private int _length;
        private bool _isInFrame;
        private bool _isDamaged;

        /// <summary>Frames dropped because they were damaged or too long.</summary>
        public int IgnoredCount { get; private set; }

        /// <summary>Returns the content of a frame when this byte ends a correct one, otherwise null.</summary>
        public string? Add(byte received)
        {
            if (received == H2Frame.Start)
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

            if (received == H2Frame.End)
            {
                _isInFrame = false;
                string? content = _isDamaged ? null : GetContent();

                if (content == null)
                {
                    IgnoredCount++;
                }

                return content;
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

            _line[_length++] = (char)received;
            return null;
        }

        private string? GetContent()
        {
            int contentLength = _length - CrcLength - 1;

            if (contentLength <= 0 || _line[contentLength] != H2Frame.CrcSeparator)
            {
                return null;
            }

            string content = new string(_line, 0, contentLength);

            return new string(_line, contentLength + 1, CrcLength) == H2Frame.ComputeCrc(content) ? content : null;
        }
    }
}
