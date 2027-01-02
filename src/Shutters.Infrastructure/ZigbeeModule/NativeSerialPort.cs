using System.IO.Ports;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The serial port of nanoFramework. Not tested on hardware.</summary>
    public sealed class NativeSerialPort : ISerialPort
    {
        // The port keeps 256 bytes by default, 22 ms at 115200 baud, while a busy box can make this thread wait 150 ms.
        // Enough here for 350 ms without reading at 115,200 bauds, whatever the number of devices.
        private const int ReceptionBufferSize = 4096;

        private readonly SerialPort _port;

        public NativeSerialPort(SerialLinkOptions options)
        {
            _port = new SerialPort(options.PortName, options.BaudRate) { ReadBufferSize = ReceptionBufferSize };
        }

        public bool IsOpen => _port.IsOpen;

        public int BytesToRead => _port.BytesToRead;

        public void Open()
        {
            _port.Open();
        }

        public void Close()
        {
            _port.Close();
        }

        public int Read(byte[] buffer, int count)
        {
            return _port.Read(buffer, 0, count);
        }

        public void Write(byte[] data)
        {
            _port.Write(data, 0, data.Length);
        }
    }
}
