using Microsoft.Extensions.DependencyInjection;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Simulation;

namespace Shutters.Device
{
    /// <summary>The only place that knows the concrete classes, and so the only one that chooses between the simulation and the Zigbee module.</summary>
    internal static class CompositionRoot
    {
        private const string SettingsPath = @"I:\settings.json";
        private const string ShuttersPath = @"I:\shutters.json";
        private const string GroupsPath = @"I:\groups.json";
        private const string ScenariosPath = @"I:\scenarios.json";
        private const string SchedulesPath = @"I:\schedules.json";
        private const string ScheduleStatePath = @"I:\schedules.state.json";
        private const string ErrorsPath = @"I:\errors.log";
        private const string PreviousErrorsPath = @"I:\errors.old.log";

        /// <summary>Created before anything else, to record a failure of the start itself.</summary>
        public static IErrorLog CreateErrorLog()
        {
            return new FileErrorLog(ErrorsPath, PreviousErrorsPath, new SystemClock(), new DebugStatusDisplay());
        }

        public static ServiceProvider CreateSimulation()
        {
            DebugStatusDisplay display = new();
            display.ShowMessage("MODE SIMULATION : aucun vrai volet n'est piloté.");
            IShutterRepository repository = ReadShutters(display);

            if (repository.GetAll().Length == 0)
            {
                display.ShowMessage("Volets simulés utilisés à la place de la configuration.");
                repository = new InMemoryShutterRepository(DemoShutters.Create());
            }

            ServiceProvider services = CreateApplication(repository, display, new SystemClock())
                .AddSingleton(typeof(SimulationOptions), CreateSimulationOptions(repository.GetAll()))
                .AddSingleton(typeof(IShutterBus), typeof(SimulatedShutterBus))
                .BuildServiceProvider();
            ShowBlockedShutters(services);

            return services;
        }

        /// <summary>
        /// Real shutters behind the Zigbee module. Only the tests use it for now.
        /// Not tested on hardware.
        /// </summary>
        public static ServiceProvider CreateWithModule(
            IByteLink link,
            ZigbeeModuleLinkOptions options,
            IStatusDisplay display,
            IErrorLog errors,
            IClock clock,
            MoveWatchOptions moveWatch,
            ScheduleWatchOptions scheduleWatch)
        {
            IShutterRepository repository = ReadShutters(display);
            UartShutterBus bus = new(link, repository, display, errors, options);
            ServiceProvider services = CreateApplication(repository, display, clock)
                .AddSingleton(typeof(IShutterBus), bus)
                .AddSingleton(typeof(IErrorLog), errors)
                .AddSingleton(typeof(MoveWatchOptions), moveWatch)
                .AddSingleton(typeof(MoveWatch), typeof(MoveWatch))
                .AddSingleton(typeof(ScheduleWatchOptions), scheduleWatch)
                .AddSingleton(typeof(ScheduleWatch), typeof(ScheduleWatch))
                .BuildServiceProvider();

            // Before the start, so that the first states are received.
            ShowBlockedShutters(services);
            bus.Start();
            ((MoveWatch)services.GetRequiredService(typeof(MoveWatch))).Start();
            ((ScheduleWatch)services.GetRequiredService(typeof(ScheduleWatch))).Start();

            return services;
        }

        /// <summary>The console is the only way to tell the user for now.</summary>
        private static void ShowBlockedShutters(ServiceProvider services)
        {
            IShutterService shutters = (IShutterService)services.GetRequiredService(typeof(IShutterService));
            IErrorMessageService messages = (IErrorMessageService)services.GetRequiredService(typeof(IErrorMessageService));
            IStatusDisplay display = (IStatusDisplay)services.GetRequiredService(typeof(IStatusDisplay));

            shutters.ShutterBlocked += (sender, e) => display.ShowMessage(messages.DescribeBlocked(e));
        }

        private static IShutterRepository ReadShutters(IStatusDisplay display)
        {
            return new JsonShutterRepository(new FileConfigurationSource(ShuttersPath), display);
        }

        /// <summary>Everything that does not depend on the link to the shutters.</summary>
        private static IServiceCollection CreateApplication(IShutterRepository repository, IStatusDisplay display, IClock clock)
        {
            ISettingsRepository settings = new JsonSettingsRepository(new FileConfigurationSource(SettingsPath), display);
            IShutterGroupRepository groups = new JsonShutterGroupRepository(
                new FileConfigurationSource(GroupsPath),
                repository,
                display);
            IScenarioRepository scenarios = new JsonScenarioRepository(
                new FileConfigurationSource(ScenariosPath),
                repository,
                groups,
                display);
            IScheduleRepository schedules = new JsonScheduleRepository(
                new FileConfigurationSource(SchedulesPath),
                scenarios,
                settings,
                display);

            return new ServiceCollection()
                .AddSingleton(typeof(IClock), clock)
                .AddSingleton(typeof(IStatusDisplay), display)
                .AddSingleton(typeof(IShutterRepository), repository)
                .AddSingleton(typeof(ISettingsRepository), settings)
                .AddSingleton(typeof(IShutterGroupRepository), groups)
                .AddSingleton(typeof(IScenarioRepository), scenarios)
                .AddSingleton(typeof(IScheduleRepository), schedules)
                .AddSingleton(typeof(IScheduleStateRepository), new JsonScheduleStateRepository(ScheduleStatePath, display))
                .AddSingleton(typeof(IShutterService), typeof(ShutterService))
                .AddSingleton(typeof(IShutterGroupService), typeof(ShutterGroupService))
                .AddSingleton(typeof(IScenarioService), typeof(ScenarioService))
                .AddSingleton(typeof(IScheduleService), typeof(ScheduleService))
                .AddSingleton(typeof(IErrorTexts), typeof(ErrorTexts))
                .AddSingleton(typeof(IErrorMessageService), typeof(ErrorMessageService))
                .AddSingleton(typeof(IStatusService), typeof(StatusService));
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
