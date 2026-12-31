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
        /// <summary>A shutter is found by its address or by its name, and an unknown one gives null.</summary>
        [TestMethod]
        public void Find_ReturnsTheMatchingShutterOrNull()
        {
            IShutterRepository repository = new InMemoryShutterRepository(
            [
                new(new ShutterId(1), "Chambre"),
                new(new ShutterId(2), "Salon"),
            ]);

            Assert.AreEqual(2, repository.GetAll().Length);
            Assert.AreEqual("Salon", repository.FindById(new ShutterId(2))!.Name);
            Assert.AreEqual("Chambre", repository.FindByName("Chambre")!.Name);
            Assert.IsNull(repository.FindById(new ShutterId(3)));
            Assert.IsNull(repository.FindByName("Cuisine"));
        }

        /// <summary>
        /// Two shutters with the same address or the same name could not be told apart, so the list is refused.
        /// </summary>
        [TestMethod]
        public void Constructor_RefusesDuplicates()
        {
            Assert.ThrowsException(typeof(ArgumentException), () => new InMemoryShutterRepository(
            [
                new(new ShutterId(1), "Chambre"),
                new(new ShutterId(1), "Salon"),
            ]));
            Assert.ThrowsException(typeof(ArgumentException), () => new InMemoryShutterRepository(
            [
                new(new ShutterId(1), "Chambre"),
                new(new ShutterId(2), "Chambre"),
            ]));
        }
    }
}
