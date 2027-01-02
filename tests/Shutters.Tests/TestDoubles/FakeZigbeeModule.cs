using System;
using System.Collections;
using System.Text;
using System.Threading;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>The Zigbee module as described by the protocol, with the faults that a real one can have.</summary>
    public class FakeZigbeeModule : IByteLink
    {
        public const string DefaultNetwork = "00124B00000000F0";

        private readonly ZigbeeModuleFrameReader _reader = new();
        private readonly Queue _toSend = new();
        private readonly Hashtable _orderNumbers = [];
        private readonly AutoResetEvent _hasBytes = new(false);

        /// <summary>Receives requests but never answers.</summary>
        public bool IsMute { get; set; }

        /// <summary>The cable is unplugged: every call throws.</summary>
        public bool IsBroken { get; set; }

        /// <summary>When set, sending fails while the box can still listen.</summary>
        public bool IsWriteFailing { get; set; }

        /// <summary>Number of the next orders left without an answer.</summary>
        public int LostReplies { get; set; }

        public bool RebootsOnNextRequest { get; set; }

        /// <summary>Answer to every order and reading, for example "UNREACH". Empty when all is well.</summary>
        public string Error { get; set; } = "";

        public string Version { get; set; } = "1";

        public string Network { get; set; } = DefaultNetwork;

        /// <summary>End of the address of a device that never answers a reading, for example "2".</summary>
        public string SilentDevice { get; set; } = "";

        /// <summary>Number of the first readings refused, while the module does not know the motors yet.</summary>
        public int EarlyReadings { get; set; }

        /// <summary>Lines sent after the answer to a search.</summary>
        public string[] FoundLines { get; set; } = [];

        /// <summary>Position and movement answered to every reading.</summary>
        public string Value { get; set; } = "100 S";

        /// <summary>Sent right behind the next answer to a reading, as a shutter that starts moving at once.</summary>
        public string FrameAfterValue { get; set; } = "";

        public int HelloCount { get; private set; }

        /// <summary>How many times the box closed the link, to open it again.</summary>
        public int CloseCount { get; private set; }

        public int ReadCount { get; private set; }

        public int OrderCount { get; private set; }

        /// <summary>Orders received, without the readings: "OPEN 1, GOTO 1 33, ", with the end of the address.</summary>
        public string Orders { get; private set; } = "";

        /// <summary>End of the address of a device that refuses to join a group, for example "2".</summary>
        public string RefusedMember { get; set; } = "";

        /// <summary>An older module, which leaves the requests to join a group without an answer.</summary>
        public bool IgnoresMembers { get; set; }

        /// <summary>Requests to join a group, whatever the answer.</summary>
        public int MemberCount { get; private set; }

        /// <summary>Who joined which group: "1 4A3F, 2 4A3F, ", with the end of the address.</summary>
        public string Memberships { get; private set; } = "";

        /// <summary>Orders received for a group: "GCLOSE, GGOTO 33, ".</summary>
        public string GroupOrders { get; private set; } = "";

        /// <summary>Sent when the next order arrives, before any answer.</summary>
        public string FrameOnNextOrder { get; set; } = "";

        /// <summary>Number of the last order, without the readings.</summary>
        public string LastOrderNumber { get; private set; } = "";

        /// <summary>Last request exactly as received.</summary>
        public string LastRequest { get; private set; } = "";

        /// <summary>Number of the last order received for this device.</summary>
        public string GetOrderNumber(string address)
        {
            return (string)_orderNumbers[address]!;
        }

        public void Write(byte[] data)
        {
            if (IsBroken || IsWriteFailing)
            {
                throw new InvalidOperationException("câble débranché");
            }

            foreach (byte received in data)
            {
                string? content = _reader.Add(received);

                if (content != null)
                {
                    Answer(content);
                }
            }
        }

        public void Close()
        {
            CloseCount++;
        }

        public int Read(byte[] buffer)
        {
            if (IsBroken)
            {
                throw new InvalidOperationException("câble débranché");
            }

            if (_toSend.Count == 0)
            {
                _hasBytes.WaitOne(10, false);
            }

            lock (_toSend)
            {
                int count = 0;

                while (count < buffer.Length && _toSend.Count > 0)
                {
                    buffer[count++] = (byte)_toSend.Dequeue();
                }

                return count;
            }
        }

        public void Send(string content)
        {
            SendBytes(ZigbeeModuleFrame.Encode(content));
        }

        public void SendRaw(string text)
        {
            SendBytes(Encoding.UTF8.GetBytes(text));
        }

        private void SendBytes(byte[] bytes)
        {
            lock (_toSend)
            {
                foreach (byte value in bytes)
                {
                    _toSend.Enqueue(value);
                }
            }

            _hasBytes.Set();
        }

        private void Answer(string content)
        {
            string[] fields = content.Split(' ');
            string number = fields[1];
            LastRequest = content;

            if (fields[0] == "HELLO")
            {
                HelloCount++;

                if (!IsMute)
                {
                    Send("READY " + number + " " + Version + " " + Network);
                }

                return;
            }

            if (fields[0] == "SCAN")
            {
                Reply(fields[0], number);

                foreach (string line in FoundLines)
                {
                    Send("FOUND " + line);
                }

                return;
            }

            if (fields[0] == "MEMBER")
            {
                MemberCount++;

                if (IgnoresMembers)
                {
                    return;
                }

                if (fields[2].Substring(15) == RefusedMember)
                {
                    Send("ERR " + number + " REFUSED 89");
                    return;
                }

                Memberships += fields[2].Substring(15) + " " + fields[3] + ", ";
                Reply(fields[0], number);
                return;
            }

            if (fields[0][0] == 'G' && fields[0] != "GOTO")
            {
                GroupOrders += fields[0] + (fields.Length > 3 ? " " + fields[3] : "") + ", ";
                Reply(fields[0], number);
                return;
            }

            if (fields[0] == "READ")
            {
                ReadCount++;

                if (ReadCount <= EarlyReadings || fields[2].Substring(15) == SilentDevice)
                {
                    Send("ERR " + number + " UNREACH");
                    return;
                }
            }
            else
            {
                LastOrderNumber = number;
                _orderNumbers[fields[2]] = number;
                OrderCount++;
                Orders += fields[0] + " " + fields[2].Substring(15) + (fields.Length > 3 ? " " + fields[3] : "") + ", ";
            }

            if (fields[0] != "READ" && FrameOnNextOrder.Length > 0)
            {
                Send(FrameOnNextOrder);
                FrameOnNextOrder = "";
            }

            if (RebootsOnNextRequest)
            {
                RebootsOnNextRequest = false;
                Send("BOOT");
            }
            else if (LostReplies > 0 && fields[0] != "READ")
            {
                LostReplies--;
            }
            else if (!IsMute)
            {
                Reply(fields[0], number);
            }
        }

        private void Reply(string type, string number)
        {
            if (Error.Length > 0)
            {
                Send("ERR " + number + " " + Error);
            }
            else if (type == "READ")
            {
                Send("VALUE " + number + " " + Value);

                if (FrameAfterValue.Length > 0)
                {
                    Send(FrameAfterValue);
                }
            }
            else
            {
                Send("OK " + number);
            }
        }
    }
}
