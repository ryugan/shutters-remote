using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Shutters.Application;
using Shutters.Domain;

namespace Shutters.Device
{
    public static class Program
    {
        public static void Main()
        {
            IErrorLog errors = CompositionRoot.CreateErrorLog();

            // The console is the only way to read the log for now.
            Debug.WriteLine("Journal des erreurs :\n" + errors.Read());
            errors.RecordStart(ThisAssembly.AssemblyInformationalVersion);

            try
            {
                Run();
            }
            catch (Exception error)
            {
                errors.Record("Programme principal", error);
                errors.RecordStop("à cause d'une erreur non prévue");
                throw;
            }
        }

        private static void Run()
        {
            ServiceProvider services = CompositionRoot.CreateSimulation();

            // Resolved now so that it follows the shutters from the start.
            services.GetRequiredService(typeof(IShutterService));
            ((IStatusService)services.GetRequiredService(typeof(IStatusService))).ShowStartup();

            Thread.Sleep(Timeout.Infinite);
        }
    }
}
