using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Shutters.Application;

namespace Shutters.Device
{
    public static class Program
    {
        public static void Main()
        {
            ServiceProvider services = CompositionRoot.CreateSimulation();

            // Resolved now so that it follows the shutters from the start.
            services.GetRequiredService(typeof(IShutterService));
            ((IStatusService)services.GetRequiredService(typeof(IStatusService))).ShowStartup();

            Thread.Sleep(Timeout.Infinite);
        }
    }
}
