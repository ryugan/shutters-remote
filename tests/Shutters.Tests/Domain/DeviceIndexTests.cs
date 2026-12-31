using System;
using nanoFramework.TestFramework;
using Shutters.Domain.Model;

namespace Shutters.Tests.Domain
{
    [TestClass]
    public class DeviceIndexTests
    {
        /// <summary>Each device is found at its place, and an unknown one nowhere, whatever the size of the list.</summary>
        [TestMethod]
        public void Find_GivesThePlaceInTheList()
        {
            int[] counts = [0, 1, 2, 3, 50, 200];

            foreach (int count in counts)
            {
                DeviceId[] ids = new DeviceId[count];

                for (int i = 0; i < count; i++)
                {
                    ids[i] = new DeviceId(0x00124B0000000001 + (ulong)i);
                }

                DeviceIndex index = new(ids);

                for (int i = 0; i < count; i++)
                {
                    Assert.AreEqual(i, index.Find(new DeviceId(0x00124B0000000001 + (ulong)i)));
                }

                Assert.AreEqual(-1, index.Find(new DeviceId(0x00124B0000000001 + (ulong)count)));
            }
        }

        /// <summary>
        /// Addresses that end the same way want the same slot. They are still told apart, on all 64 bits.
        /// </summary>
        [TestMethod]
        public void Find_TellsCloseAddressesApart()
        {
            DeviceId[] ids = [new(0x0000000100000000), new(0x0000000000000001), new(0x0000001100000010), new(0x0000000000000101)];
            DeviceIndex index = new(ids);

            for (int i = 0; i < ids.Length; i++)
            {
                Assert.AreEqual(i, index.Find(ids[i]));
            }

            Assert.AreEqual(-1, index.Find(new DeviceId(0x0000010100000100)));
        }

        /// <summary>An address given twice gives its first place, as a walk through the list would.</summary>
        [TestMethod]
        public void Find_GivesTheFirstOfTwoIdenticalAddresses()
        {
            DeviceIndex index = new([new DeviceId(7), new DeviceId(8), new DeviceId(7)]);

            Assert.AreEqual(0, index.Find(new DeviceId(7)));
            Assert.AreEqual(1, index.Find(new DeviceId(8)));
        }

        /// <summary>The list is required.</summary>
        [TestMethod]
        public void Constructor_RefusesNull()
        {
            Assert.ThrowsException(typeof(ArgumentNullException), () => new DeviceIndex(null!));
            Assert.ThrowsException(typeof(ArgumentNullException), () => DeviceIndex.Of(null!));
        }
    }
}
