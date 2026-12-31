using System;
using System.IO.Ports;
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

        // The port keeps 256 bytes by default, 22 ms at 115200 baud, while a busy box can make this thread wait 150 ms.
        // Enough here for 350 ms without reading at 115,200 bauds, whatever the number of devices.
        private const int ReceptionBufferSize = 4096;

        private readonly SerialPort _port;
        private readonly SerialLinkOptions _options;
        private readonly ISerialPins _pins;

        // One thread must not close the port while the other uses it.
        private readonly object _lock = new();

        public SerialByteLink(SerialLinkOptions options, ISerialPins pins)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            _options = options;
            _pins = pins ?? throw new ArgumentNullException(nameof(pins));
            _port = new SerialPort(options.PortName, options.BaudRate) { ReadBufferSize = ReceptionBufferSize };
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
                // By default, nanoFramework puts both directions on pin 0 without a word.
                _pins.Assign(_options);
                _port.Open();
            }
        }
    }
}
