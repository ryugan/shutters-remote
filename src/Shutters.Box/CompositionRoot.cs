using System;
using Microsoft.Extensions.DependencyInjection;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;
using Shutters.Simulation;

namespace Shutters.Box
{
    /// <summary>The only place that knows the concrete classes, and so the only one that chooses between the simulation and the Zigbee module.</summary>
    internal static class CompositionRoot
    {
        private const string SettingsPath = @"I:\settings.json";
        private const string TechnicalSettingsPath = @"I:\technical.json";
        private const string DevicesPath = @"I:\devices.json";
        private const string GroupsPath = @"I:\groups.json";
        private const string ScenariosPath = @"I:\scenarios.json";
        private const string SchedulesPath = @"I:\schedules.json";
        private const string ScheduleStatePath = @"I:\schedules.state.json";
        private const string ErrorsPath = @"I:\errors.log";
        private const string PreviousErrorsPath = @"I:\errors.old.log";

        // Shared, so that the console and the log count from the same start.
        private static readonly SystemClock Clock = new();
        private static readonly TimeSpan ResourcePeriod = TimeSpan.FromSeconds(30);

        /// <summary>Created before anything else, to record a failure of the start itself.</summary>
        public static IErrorLog CreateErrorLog()
        {
            return new FileErrorLog(ErrorsPath, PreviousErrorsPath, Clock, new DebugStatusDisplay(Clock));
        }

        /// <summary>The wire to the Zigbee module, on the connector of the box: G2 sends, G1 receives. Not tested on hardware.</summary>
        public static IByteLink CreateSerialLink()
        {
            SerialLinkOptions options = new("COM2", transmitPin: 2, receivePin: 1);

            return new SerialByteLink(new NativeSerialPort(options), options, new Esp32SerialPins());
        }

        public static IStatusDisplay CreateDisplay()
        {
            return new DebugStatusDisplay(Clock);
        }

        public static ServiceProvider CreateSimulation(IStatusDisplay display, IErrorLog errors)
        {
            display.ShowMessage(LogLevel.Warning, nameof(CompositionRoot), "MODE SIMULATION : aucun vrai appareil n'est piloté.");
            TechnicalSettings technical = ReadTechnicalSettings(display);

            if (technical.SendingMode == SendingMode.Group)
            {
                display.ShowMessage(
                    LogLevel.Warning,
                    nameof(CompositionRoot),
                    "sendingMode « group » sans effet en simulation : les ordres partent un par un.");
            }

            IDeviceRepository repository = ReadDevices(technical, display, errors);

            if (repository.GetAll().Length == 0)
            {
                display.ShowMessage(LogLevel.Warning, nameof(CompositionRoot), "Appareils simulés utilisés à la place de la configuration.");
                repository = new InMemoryDeviceRepository(DemoShutters.Create());
            }

            ServiceProvider services = CreateApplication(technical, repository, ReadGroups(repository, display), display, errors, Clock)
                .AddSingleton(typeof(SimulationOptions), CreateSimulationOptions(repository.GetAll()))
                .AddSingleton(typeof(IDeviceBus), typeof(SimulatedDeviceBus))
                .BuildServiceProvider();
            ShowBlockedShutters(services);

            return services;
        }

        /// <summary>
        /// Real devices behind the Zigbee module. Only the tests use it for now.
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
            TechnicalSettings technical = ReadTechnicalSettings(display);
            IDeviceRepository repository = ReadDevices(technical, display, errors);
            IDeviceGroupRepository groups = ReadGroups(repository, display);
            GroupSendingOptions sending = GroupSendingOptions.For(technical.SendingMode);
            UartDeviceBus bus = new(
                link,
                repository,
                display,
                errors,
                options,
                sending.OrdersAtOnce,
                sending.UsesGroups ? new ZigbeeGroups(repository.GetAll(), groups.GetAll(), display) : null);
            ServiceProvider services = CreateApplication(technical, repository, groups, display, errors, clock)
                .AddSingleton(typeof(IDeviceBus), bus)
                .AddSingleton(typeof(IDeviceNetwork), bus)
                .AddSingleton(typeof(INetworkCheck), typeof(NetworkCheck))
                .AddSingleton(typeof(IErrorLog), errors)
                .AddSingleton(typeof(MoveWatchOptions), moveWatch)
                .AddSingleton(typeof(MoveWatch), typeof(MoveWatch))
                .AddSingleton(typeof(ScheduleWatchOptions), scheduleWatch)
                .AddSingleton(typeof(ScheduleWatch), typeof(ScheduleWatch))
                .BuildServiceProvider();

            // Before the start, so that the first states are received.
            ShowBlockedShutters(services);
            services.GetRequiredService(typeof(INetworkCheck));

            // Created now rather than at the first order: they prepare their commands.
            services.GetRequiredService(typeof(IScenarioService));
            services.GetRequiredService(typeof(IDeviceGroupService));
            bus.Start();
            ((MoveWatch)services.GetRequiredService(typeof(MoveWatch))).Start();
            ((ScheduleWatch)services.GetRequiredService(typeof(ScheduleWatch))).Start();

            return services;
        }

        /// <summary>The console is the only way to tell the user for now.</summary>
        private static void ShowBlockedShutters(ServiceProvider services)
        {
            IDeviceService devices = (IDeviceService)services.GetRequiredService(typeof(IDeviceService));
            IErrorMessageService messages = (IErrorMessageService)services.GetRequiredService(typeof(IErrorMessageService));
            IStatusDisplay display = (IStatusDisplay)services.GetRequiredService(typeof(IStatusDisplay));

            devices.ShutterBlocked += (sender, e) => display.ShowMessage(LogLevel.Warning, nameof(CompositionRoot), messages.DescribeBlocked(e));
        }

        /// <summary>Read first: they decide what the reading of the other files may trace and keep.</summary>
        private static TechnicalSettings ReadTechnicalSettings(IStatusDisplay display)
        {
            TechnicalSettings technical = new JsonTechnicalSettingsRepository(
                new FileConfigurationSource(TechnicalSettingsPath),
                display).Get();
            display.ShowsDetails = technical.IsDebug;

            return technical;
        }

        private static IDeviceRepository ReadDevices(TechnicalSettings technical, IStatusDisplay display, IErrorLog errors)
        {
            return new JsonDeviceRepository(
                new FileConfigurationSource(DevicesPath),
                display,
                errors,
                technical.MaxDevices);
        }

        private static IDeviceGroupRepository ReadGroups(IDeviceRepository repository, IStatusDisplay display)
        {
            return new JsonDeviceGroupRepository(new FileConfigurationSource(GroupsPath), repository, display);
        }

        /// <summary>Everything that does not depend on the link to the devices.</summary>
        private static IServiceCollection CreateApplication(
            TechnicalSettings technical,
            IDeviceRepository repository,
            IDeviceGroupRepository groups,
            IStatusDisplay display,
            IErrorLog errors,
            IClock clock)
        {
            ISettingsRepository settings = new JsonSettingsRepository(new FileConfigurationSource(SettingsPath), display);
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

            IServiceCollection services = new ServiceCollection()
                .AddSingleton(typeof(IClock), clock)
                .AddSingleton(typeof(IStatusDisplay), display)
                .AddSingleton(typeof(IDeviceRepository), repository)
                .AddSingleton(typeof(ISettingsRepository), settings)
                .AddSingleton(typeof(IDeviceGroupRepository), groups)
                .AddSingleton(typeof(IScenarioRepository), scenarios)
                .AddSingleton(typeof(IScheduleRepository), schedules)
                .AddSingleton(typeof(IScheduleStateRepository), new JsonScheduleStateRepository(ScheduleStatePath, display))
                .AddSingleton(typeof(GroupSendingOptions), GroupSendingOptions.For(technical.SendingMode))
                .AddSingleton(typeof(IDeviceService), typeof(DeviceService))
                .AddSingleton(typeof(IDeviceGroupService), typeof(DeviceGroupService))
                .AddSingleton(typeof(IScenarioService), typeof(ScenarioService))
                .AddSingleton(typeof(IScheduleService), typeof(ScheduleService))
                .AddSingleton(typeof(IErrorTexts), typeof(ErrorTexts))
                .AddSingleton(typeof(IErrorMessageService), typeof(ErrorMessageService))
                .AddSingleton(typeof(IStatusService), typeof(StatusService));

            if (technical.IsDebug)
            {
                ResourceWatch watch = new(new ResourceMeter(), display, errors, ResourcePeriod);
                watch.Start();
                services.AddSingleton(typeof(ResourceWatch), watch);
            }

            return services;
        }

        private static SimulationOptions CreateSimulationOptions(Device[] devices)
        {
            DeviceId[] ids = new DeviceId[devices.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = devices[i].Id;
            }

            return new SimulationOptions(ids, Position.Open, SimulationOptions.DefaultFullTravelTime);
        }
    }
}
