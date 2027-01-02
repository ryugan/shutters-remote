using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Shutters.Application;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Box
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
                Run(errors);
            }
            catch (Exception error)
            {
                errors.Record(nameof(Program), error);
                errors.RecordStop(LogLevel.Critical, "à cause d'une erreur non prévue");
                throw;
            }
        }

        private static void Run(IErrorLog errors)
        {
            ServiceProvider services = CompositionRoot.CreateSimulation(CompositionRoot.CreateDisplay(), errors);

            ((IStatusService)services.GetRequiredService(typeof(IStatusService))).ShowStartup();

            Thread.Sleep(Timeout.Infinite);
        }
    }
}
