using System;
using System.Collections;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>
    /// A serial port with the reception buffer of nanoFramework 1.18 (HAL_RingBuffer, in nanoHAL.h) and its two faults.
    /// The driver adds the bytes received without any lock, so they can arrive in the middle of a reading. Here they
    /// always do: what is rare on a chip happens every time.
    /// </summary>
    public class FlawedSerialPort : ISerialPort
    {
        // Small, so that the positions often start again from 0.
        private readonly byte[] _buffer = new byte[200];
        private readonly byte[] _received = new byte[64];
        private readonly Queue _wire = new();
        private readonly FakeZigbeeModule _module;
        private int _readIndex;
        private int _writeIndex;
        private int _size;
        private byte[]? _arrivingLine;

        public FlawedSerialPort(FakeZigbeeModule module)
        {
            _module = module;
        }

        /// <summary>
        /// When set, this line comes before each line of the module, which then arrives while this one is read.
        /// </summary>
        public byte[]? LineBefore { get; set; }

        /// <summary>
        /// The next bytes are stored but not counted: the reading and the driver changed the size together, and one of
        /// the two changes was lost. Everything is then late, without end.
        /// </summary>
        public bool ForgetsToCountOnce { get; set; }

        public bool IsOpen { get; private set; }

        public int BytesToRead
        {
            get
            {
                if (_arrivingLine == null)
                {
                    byte[]? line = TakeLine();

                    if (line != null && LineBefore != null)
                    {
                        _arrivingLine = line;
                        line = LineBefore;
                    }

                    Push(line);
                }

                return _size;
            }
        }

        public void Open()
        {
            IsOpen = true;
            _readIndex = 0;
            _writeIndex = 0;
            _size = 0;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public int Read(byte[] buffer, int count)
        {
            if (count > _size)
            {
                throw new InvalidOperationException("délai dépassé");
            }

            for (int i = 0; i < count; i++)
            {
                buffer[i] = _buffer[_readIndex];
                _readIndex = (_readIndex + 1) % _buffer.Length;
            }

            _size -= count;
            byte[]? line = _arrivingLine;
            _arrivingLine = null;

            if (_size == 0 && _writeIndex == _readIndex)
            {
                // The driver has already copied the bytes at the old place when the positions go back to 0.
                CopyToBuffer(line);
                _readIndex = 0;
                _writeIndex = 0;
                Advance(line);
            }
            else
            {
                Push(line);
            }

            return count;
        }

        public void Write(byte[] data)
        {
            _module.Write(data);
        }

        private void Push(byte[]? line)
        {
            CopyToBuffer(line);
            Advance(line);
        }

        private void CopyToBuffer(byte[]? line)
        {
            for (int i = 0; line != null && i < line.Length; i++)
            {
                _buffer[(_writeIndex + i) % _buffer.Length] = line[i];
            }
        }

        private void Advance(byte[]? line)
        {
            if (line == null)
            {
                return;
            }

            _writeIndex = (_writeIndex + line.Length) % _buffer.Length;

            if (ForgetsToCountOnce)
            {
                ForgetsToCountOnce = false;
                return;
            }

            _size += line.Length;
        }

        private byte[]? TakeLine()
        {
            if (_wire.Count == 0)
            {
                int count = _module.Read(_received);

                for (int i = 0; i < count; i++)
                {
                    _wire.Enqueue(_received[i]);
                }
            }

            ArrayList line = [];

            while (_wire.Count > 0)
            {
                byte value = (byte)_wire.Dequeue();
                line.Add(value);

                if (value == ZigbeeModuleFrame.End)
                {
                    break;
                }
            }

            return line.Count == 0 ? null : (byte[])line.ToArray(typeof(byte));
        }
    }
}
