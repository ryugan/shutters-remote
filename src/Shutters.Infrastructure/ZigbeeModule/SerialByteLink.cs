using System;
using System.Threading;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>
    /// The serial port of the Zigbee module, opened on its pins at the first call and again after a failure. Not
    /// tested on hardware.
    /// </summary>
    public sealed class SerialByteLink : IByteLink
    {
        private const int EmptyDelay = 10;

        private readonly ISerialPort _port;
        private readonly SerialLinkOptions _options;
        private readonly ISerialPins _pins;

        // One thread must not close the port while the other uses it.
        private readonly object _lock = new();

        public SerialByteLink(ISerialPort port, SerialLinkOptions options, ISerialPins pins)
        {
            _port = port ?? throw new ArgumentNullException(nameof(port));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _pins = pins ?? throw new ArgumentNullException(nameof(pins));
        }

        public void Write(byte[] data)
        {
            lock (_lock)
            {
                try
                {
                    OpenIfNeeded();
                    _port.Write(data);
                }
                catch (Exception)
                {
                    _port.Close();
                    throw;
                }
            }
        }

        public void Close()
        {
            lock (_lock)
            {
                _port.Close();
            }
        }

        public int Read(byte[] buffer)
        {
            int count = ReadReceived(buffer);

            if (count == 0)
            {
                // Outside the lock, so that an order does not wait.
                Thread.Sleep(EmptyDelay);
                count = ReadReceived(buffer);
            }

            return count;
        }

        /// <summary>
        /// Always leaves one byte in the port. When nanoFramework 1.18 empties its buffer, it puts its positions back to
        /// 0 without a lock: bytes received at that moment are lost, and the old ones are read again in their place.
        /// </summary>
        private int ReadReceived(byte[] buffer)
        {
            lock (_lock)
            {
                try
                {
                    OpenIfNeeded();
                    int available = _port.BytesToRead - 1;
                    int count = available < buffer.Length ? available : buffer.Length;

                    return count <= 0 ? 0 : _port.Read(buffer, count);
                }
                catch (Exception)
                {
                    _port.Close();
                    throw;
                }
            }
        }

        private void OpenIfNeeded()
        {
            if (!_port.IsOpen)
            {
                // By default, nanoFramework puts both directions on pin 0 without a word.
                _pins.Assign(_options);
                _port.Open();
            }
        }
    }
}
