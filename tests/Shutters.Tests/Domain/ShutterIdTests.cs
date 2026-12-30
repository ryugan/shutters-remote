using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class ShutterIdTests
    {
        [TestMethod]
        public void Constructor_RefusesZero()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new ShutterId(0));
        }

        [TestMethod]
        public void Equals_ComparesAll64Bits()
        {
            ShutterId id = new ShutterId(0x00124B0000000001);

            Assert.IsTrue(id.Equals(new ShutterId(0x00124B0000000001)));
            Assert.AreEqual(id.GetHashCode(), new ShutterId(0x00124B0000000001).GetHashCode());
            Assert.IsFalse(id.Equals(new ShutterId(0x00124C0000000001)));
            Assert.IsFalse(id.Equals(null));
        }

        [TestMethod]
        public void ToString_WritesSixteenHexadecimalDigits()
        {
            Assert.AreEqual("0x00124B00000000AF", new ShutterId(0x00124B00000000AF).ToString());
            Assert.AreEqual("0xFFFFFFFFFFFFFFFF", new ShutterId(ulong.MaxValue).ToString());
        }

        [TestMethod]
        public void TryParse_ReadsWhatToStringWrites()
        {
            Assert.IsTrue(ShutterId.TryParse("0x00124B00000000aF", out ShutterId? id));
            Assert.AreEqual("0x00124B00000000AF", id!.ToString());
        }

        [TestMethod]
        public void TryParse_RefusesMalformedAddresses()
        {
            string?[] malformed = new string?[]
            {
                null,
                "",
                "0x1234",
                "00124B00000000010",
                "0x00124B000000000G",
                "0x00124B00000000011",
                "0x0000000000000000",
            };

            foreach (string? address in malformed)
            {
                Assert.IsFalse(ShutterId.TryParse(address, out ShutterId? id), address ?? "null");
                Assert.IsNull(id);
            }
        }
    }
}
