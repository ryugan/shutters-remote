using System;
using Microsoft.Extensions.DependencyInjection;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Simulation;

namespace Shutters.Tests.Application
{
    [TestClass]
    public class ContainerTests
    {
        /// <summary>
        /// The service built by dependency injection drives the simulator, and asking for it twice gives the same
        /// instance. Two instances would each keep their own last known states.
        /// </summary>
        [TestMethod]
        public void Container_ResolvesTheServiceWithTheSimulatedBus()
        {
            Shutter[] shutters = DemoShutters.Create();
            SimulationOptions options = new(
                [shutters[0].Id],
                Position.Open,
                SimulationOptions.DefaultFullTravelTime);

            using (ServiceProvider provider = new ServiceCollection()
                .AddSingleton(typeof(IClock), typeof(SystemClock))
                .AddSingleton(typeof(SimulationOptions), options)
                .AddSingleton(typeof(IShutterRepository), new InMemoryShutterRepository(shutters))
                .AddSingleton(typeof(IShutterBus), typeof(SimulatedShutterBus))
                .AddSingleton(typeof(IShutterService), typeof(ShutterService))
                .BuildServiceProvider())
            {
                IShutterService service = (IShutterService)provider.GetService(typeof(IShutterService));

                Assert.AreEqual(100, service.ReadState(shutters[0].Id).Position.Percent);
                Assert.IsTrue(service == provider.GetService(typeof(IShutterService)));
            }
        }
    }
}
