using System;
using nanoFramework.TestFramework;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class InMemoryShutterRepositoryTests
    {
        [TestMethod]
        public void Find_ReturnsTheMatchingShutterOrNull()
        {
            IShutterRepository repository = new InMemoryShutterRepository(new Shutter[]
            {
                new Shutter(new ShutterId(1), "Chambre"),
                new Shutter(new ShutterId(2), "Salon"),
            });

            Assert.AreEqual(2, repository.GetAll().Length);
            Assert.AreEqual("Salon", repository.FindById(new ShutterId(2))!.Name);
            Assert.AreEqual("Chambre", repository.FindByName("Chambre")!.Name);
            Assert.IsNull(repository.FindById(new ShutterId(3)));
            Assert.IsNull(repository.FindByName("Cuisine"));
        }

        [TestMethod]
        public void Constructor_RefusesDuplicates()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new InMemoryShutterRepository(new Shutter[]
            {
                new Shutter(new ShutterId(1), "Chambre"),
                new Shutter(new ShutterId(1), "Salon"),
            }));
            Assert.ThrowsException(typeof(ArgumentException), () => new InMemoryShutterRepository(new Shutter[]
            {
                new Shutter(new ShutterId(1), "Chambre"),
                new Shutter(new ShutterId(2), "Chambre"),
            }));
        }
    }
}
