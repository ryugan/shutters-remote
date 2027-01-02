using System.Text;
using nanoFramework.TestFramework;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class ZigbeeModuleFrameTests
    {
        /// <summary>
        /// The reference value of CRC-16/CCITT-FALSE, and frames computed outside this code. The C program of the
        /// module has to find exactly the same ones.
        /// </summary>
        [TestMethod]
        public void Encode_GivesTheFramesOfTheProtocol()
        {
            Assert.AreEqual("$123456789*29B1\n", Encode("123456789"));
            Assert.AreEqual("$BOOT*312B\n", Encode("BOOT"));
            Assert.AreEqual("$HELLO 1 1*AF90\n", Encode("HELLO 1 1"));
            Assert.AreEqual("$GOTO 3 00124B0000000001 33*EBB7\n", Encode("GOTO 3 00124B0000000001 33"));
            Assert.AreEqual("$ERR 4 UNREACH*041E\n", Encode("ERR 4 UNREACH"));
        }

        /// <summary>
        /// A correct frame gives its content, with or without a carriage return before the end of the line.
        /// </summary>
        [TestMethod]
        public void Reader_GivesTheContentOfACorrectFrame()
        {
            ZigbeeModuleFrameReader reader = new();

            Assert.AreEqual("BOOT|", Read(reader, "$BOOT*312B\n"));
            Assert.AreEqual("BOOT|", Read(reader, "$BOOT*312B\r\n"));
            Assert.AreEqual("BOOT|OK 3|", Read(reader, "$BOOT*312B\n$OK 3*D338\n"));
            Assert.AreEqual(0, reader.IgnoredCount);
        }

        /// <summary>
        /// The serial port cuts the text anywhere: a frame received in two pieces is still one frame.
        /// </summary>
        [TestMethod]
        public void Reader_JoinsAFrameReceivedInPieces()
        {
            ZigbeeModuleFrameReader reader = new();

            Assert.AreEqual("", Read(reader, "$BO"));
            Assert.AreEqual("BOOT|", Read(reader, "OT*312B\n"));
        }

        /// <summary>
        /// The module writes text of its own when it starts, sometimes stuck to the first frame. Each "$" starts again,
        /// so the frame survives, however long the noise is.
        /// </summary>
        [TestMethod]
        public void Reader_SkipsTheNoiseBeforeAFrame()
        {
            ZigbeeModuleFrameReader reader = new();
            string noise = "";

            for (int i = 0; i < 100; i++)
            {
                noise += "boot: ";
            }

            Assert.AreEqual("BOOT|", Read(reader, noise + "\r\n" + noise + "$BOOT*312B\n"));
            Assert.AreEqual("BOOT|", Read(reader, "$OK 3*D3$BOOT*312B\n"));
        }

        /// <summary>A damaged frame is dropped and counted, and the next one is read normally.</summary>
        [TestMethod]
        public void Reader_DropsDamagedFramesAndCountsThem()
        {
            string[] damaged =
            [
                "$BOOT*312C\n",
                "$BOOS*312B\n",
                "$BOOT*312b\n",
                "$BOOT*31\n",
                "$BOOT\n",
                "$\n",
                "$*FFFF\n",
                "$BO\u0001T*312B\n",
            ];
            ZigbeeModuleFrameReader reader = new();

            for (int i = 0; i < damaged.Length; i++)
            {
                Assert.AreEqual("BOOT|", Read(reader, damaged[i] + "$BOOT*312B\n"), damaged[i]);
                Assert.AreEqual(i + 1, reader.IgnoredCount, damaged[i]);
            }
        }

        /// <summary>
        /// The last digit of the CRC completes the frame: the end of the line stays in the serial port, and the answer
        /// must not wait for the next one. What follows a complete frame is ignored.
        /// </summary>
        [TestMethod]
        public void Reader_DoesNotWaitForTheEndOfTheLine()
        {
            ZigbeeModuleFrameReader reader = new();

            Assert.AreEqual("BOOT|", Read(reader, "$BOOT*312B"));
            Assert.AreEqual("BOOT|", Read(reader, "0\n$BOOT*312B"));
            Assert.AreEqual(0, reader.IgnoredCount);
        }

        /// <summary>Half of an old answer, then half of a new one: the CRC refuses the mix.</summary>
        [TestMethod]
        public void Reader_RefusesAMixOfTwoFrames()
        {
            ZigbeeModuleFrameReader reader = new();
            string old = Encode("STATE 00124B0000000001 40 C");
            string next = Encode("STATE 00124B0000000001 20 C");

            Assert.AreEqual("", Read(reader, old.Substring(0, 27) + next.Substring(27)));
            Assert.AreEqual(1, reader.IgnoredCount);
        }

        /// <summary>
        /// 64 bytes from "$" to the end of the line pass, 65 do not: a line that never ends must not fill the memory.
        /// </summary>
        [TestMethod]
        public void Reader_AcceptsSixtyFourBytesAndNoMore()
        {
            ZigbeeModuleFrameReader reader = new();
            string longest = new('A', 57);

            Assert.AreEqual(64, Encode(longest).Length);
            Assert.AreEqual(longest + "|", Read(reader, Encode(longest)));
            Assert.AreEqual("", Read(reader, Encode(longest + "A")));
            Assert.AreEqual(1, reader.IgnoredCount);
        }

        private static string Encode(string content)
        {
            byte[] frame = ZigbeeModuleFrame.Encode(content);
            return Encoding.UTF8.GetString(frame, 0, frame.Length);
        }

        private static string Read(ZigbeeModuleFrameReader reader, string text)
        {
            string contents = "";

            foreach (byte received in Encoding.UTF8.GetBytes(text))
            {
                string? content = reader.Add(received);

                if (content != null)
                {
                    contents += content + "|";
                }
            }

            return contents;
        }
    }
}
