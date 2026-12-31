using System;
using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class InMemoryDeviceRepositoryTests
    {
        /// <summary>A shutter is found by its address or by its name, and an unknown one gives null.</summary>
        [TestMethod]
        public void Find_ReturnsTheMatchingDeviceOrNull()
        {
            IDeviceRepository repository = new InMemoryDeviceRepository(
            [
                new Shutter(new DeviceId(1), "Chambre"),
                new Shutter(new DeviceId(2), "Salon"),
            ]);

            Assert.AreEqual(2, repository.GetAll().Length);
            Assert.AreEqual("Salon", repository.FindById(new DeviceId(2))!.Name);
            Assert.AreEqual("Chambre", repository.FindByName("Chambre")!.Name);
            Assert.IsNull(repository.FindById(new DeviceId(3)));
            Assert.IsNull(repository.FindByName("Cuisine"));
        }

        /// <summary>
        /// Two shutters with the same address or the same name could not be told apart, so the list is refused.
        /// </summary>
        [TestMethod]
        public void Constructor_RefusesDuplicates()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new InMemoryDeviceRepository(
            [
                new Shutter(new DeviceId(1), "Chambre"),
                new Shutter(new DeviceId(1), "Salon"),
            ]));
            Assert.ThrowsException(typeof(ArgumentException), () => new InMemoryDeviceRepository(
            [
                new Shutter(new DeviceId(1), "Chambre"),
                new Shutter(new DeviceId(2), "Chambre"),
            ]));
        }
    }
}
