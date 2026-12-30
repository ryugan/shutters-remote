using System;
using System.IO.Ports;
using System.Threading;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>
    /// The serial port of the Zigbee module, opened at the first call and again after a failure. Not tested on
    /// hardware.
    /// </summary>
    public sealed class SerialByteLink : IByteLink
    {
        // 115 bytes at most arrive meanwhile at 115200 baud, and the port keeps 256.
        private const int EmptyDelay = 10;

        private readonly SerialPort _port;

        // One thread must not close the port while the other uses it.
        private readonly object _lock = new();

        public SerialByteLink(SerialLinkOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            _port = new SerialPort(options.PortName, options.BaudRate);
        }

        public void Write(byte[] data)
        {
            lock (_lock)
            {
                try
                {
                    OpenIfNeeded();
                    _port.Write(data, 0, data.Length);
                }
                catch (Exception)
                {
                    _port.Close();
                    throw;
                }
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

        /// <summary>Asks only for what is there: the port waits for all the bytes asked, or throws.</summary>
        private int ReadReceived(byte[] buffer)
        {
            lock (_lock)
            {
                try
                {
                    OpenIfNeeded();
                    int received = _port.BytesToRead;
                    int count = received < buffer.Length ? received : buffer.Length;

                    return count == 0 ? 0 : _port.Read(buffer, 0, count);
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
                _port.Open();
            }
        }
    }
}
