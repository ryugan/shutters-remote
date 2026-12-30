using Microsoft.Extensions.DependencyInjection;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Simulation;

namespace Shutters.Device
{
    /// <summary>The only place that knows the concrete classes, and so the only one that chooses the simulation.</summary>
    internal static class CompositionRoot
    {
        private const string SettingsPath = @"I:\settings.json";
        private const string ShuttersPath = @"I:\shutters.json";
        private const string GroupsPath = @"I:\groups.json";
        private const string ScenariosPath = @"I:\scenarios.json";

        public static ServiceProvider CreateSimulation()
        {
            DebugStatusDisplay display = new DebugStatusDisplay();
            display.ShowMessage("MODE SIMULATION : aucun vrai volet n'est piloté.");
            ISettingsRepository settings = new JsonSettingsRepository(new FileConfigurationSource(SettingsPath), display);
            IShutterRepository repository = new JsonShutterRepository(new FileConfigurationSource(ShuttersPath), display);

            if (repository.GetAll().Length == 0)
            {
                display.ShowMessage("Volets simulés utilisés à la place de la configuration.");
                repository = new InMemoryShutterRepository(DemoShutters.Create());
            }

            IShutterGroupRepository groups = new JsonShutterGroupRepository(
                new FileConfigurationSource(GroupsPath),
                repository,
                display);
            IScenarioRepository scenarios = new JsonScenarioRepository(
                new FileConfigurationSource(ScenariosPath),
                repository,
                groups,
                display);

            return new ServiceCollection()
                .AddSingleton(typeof(IStatusDisplay), display)
                .AddSingleton(typeof(IClock), typeof(SystemClock))
                .AddSingleton(typeof(IShutterRepository), repository)
                .AddSingleton(typeof(ISettingsRepository), settings)
                .AddSingleton(typeof(IShutterGroupRepository), groups)
                .AddSingleton(typeof(IScenarioRepository), scenarios)
                .AddSingleton(typeof(SimulationOptions), CreateSimulationOptions(repository.GetAll()))
                .AddSingleton(typeof(IShutterBus), typeof(SimulatedShutterBus))
                .AddSingleton(typeof(IShutterService), typeof(ShutterService))
                .AddSingleton(typeof(IShutterGroupService), typeof(ShutterGroupService))
                .AddSingleton(typeof(IScenarioService), typeof(ScenarioService))
                .AddSingleton(typeof(IErrorTexts), typeof(ErrorTexts))
                .AddSingleton(typeof(IErrorMessageService), typeof(ErrorMessageService))
                .AddSingleton(typeof(IStatusService), typeof(StatusService))
                .BuildServiceProvider();
        }

        private static SimulationOptions CreateSimulationOptions(Shutter[] shutters)
        {
            ShutterId[] ids = new ShutterId[shutters.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = shutters[i].Id;
            }

            return new SimulationOptions(ids, Position.Open, SimulationOptions.DefaultFullTravelTime);
        }
    }
}
