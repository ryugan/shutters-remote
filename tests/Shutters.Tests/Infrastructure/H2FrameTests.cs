using System.Text;
using nanoFramework.TestFramework;
using Shutters.Infrastructure.H2;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class H2FrameTests
    {
        // The reference value of CRC-16/CCITT-FALSE, and frames computed outside this code. The C program of the H2
        // has to find exactly the same ones.
        [TestMethod]
        public void Encode_GivesTheFramesOfTheProtocol()
        {
            Assert.AreEqual("$123456789*29B1\n", H2Frame.Encode("123456789"));
            Assert.AreEqual("$BOOT*312B\n", H2Frame.Encode("BOOT"));
            Assert.AreEqual("$HELLO 1 1*AF90\n", H2Frame.Encode("HELLO 1 1"));
            Assert.AreEqual("$GOTO 3 00124B0000000001 33*EBB7\n", H2Frame.Encode("GOTO 3 00124B0000000001 33"));
            Assert.AreEqual("$ERR 4 UNREACH*041E\n", H2Frame.Encode("ERR 4 UNREACH"));
        }

        // A correct frame gives its content, with or without a carriage return before the end of the line.
        [TestMethod]
        public void Reader_GivesTheContentOfACorrectFrame()
        {
            H2FrameReader reader = new H2FrameReader();

            Assert.AreEqual("BOOT|", Read(reader, "$BOOT*312B\n"));
            Assert.AreEqual("BOOT|", Read(reader, "$BOOT*312B\r\n"));
            Assert.AreEqual("BOOT|OK 3|", Read(reader, "$BOOT*312B\n$OK 3*D338\n"));
            Assert.AreEqual(0, reader.IgnoredCount);
        }

        // The serial port cuts the text anywhere: a frame received in two pieces is still one frame.
        [TestMethod]
        public void Reader_JoinsAFrameReceivedInPieces()
        {
            H2FrameReader reader = new H2FrameReader();

            Assert.AreEqual("", Read(reader, "$BO"));
            Assert.AreEqual("BOOT|", Read(reader, "OT*312B\n"));
        }

        // The H2 writes text of its own when it starts, sometimes stuck to the first frame. Each "$" starts again, so
        // the frame survives, however long the noise is.
        [TestMethod]
        public void Reader_SkipsTheNoiseBeforeAFrame()
        {
            H2FrameReader reader = new H2FrameReader();
            string noise = "";

            for (int i = 0; i < 100; i++)
            {
                noise += "boot: ";
            }

            Assert.AreEqual("BOOT|", Read(reader, noise + "\r\n" + noise + "$BOOT*312B\n"));
            Assert.AreEqual("BOOT|", Read(reader, "$OK 3*D3$BOOT*312B\n"));
        }

        // A damaged frame is dropped and counted, and the next one is read normally.
        [TestMethod]
        public void Reader_DropsDamagedFramesAndCountsThem()
        {
            string[] damaged = new string[]
            {
                "$BOOT*312C\n",
                "$BOOS*312B\n",
                "$BOOT*312b\n",
                "$BOOT*31\n",
                "$BOOT\n",
                "$\n",
                "$*FFFF\n",
                "$BOOT*312B0\n",
                "$BO\u0001T*312B\n",
            };
            H2FrameReader reader = new H2FrameReader();

            for (int i = 0; i < damaged.Length; i++)
            {
                Assert.AreEqual("BOOT|", Read(reader, damaged[i] + "$BOOT*312B\n"), damaged[i]);
                Assert.AreEqual(i + 1, reader.IgnoredCount, damaged[i]);
            }
        }

        // 64 bytes from "$" to the end of the line pass, 65 do not: a line that never ends must not fill the memory.
        [TestMethod]
        public void Reader_AcceptsSixtyFourBytesAndNoMore()
        {
            H2FrameReader reader = new H2FrameReader();
            string longest = new string('A', 57);

            Assert.AreEqual(64, H2Frame.Encode(longest).Length);
            Assert.AreEqual(longest + "|", Read(reader, H2Frame.Encode(longest)));
            Assert.AreEqual("", Read(reader, H2Frame.Encode(longest + "A")));
            Assert.AreEqual(1, reader.IgnoredCount);
        }

        private static string Read(H2FrameReader reader, string text)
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
