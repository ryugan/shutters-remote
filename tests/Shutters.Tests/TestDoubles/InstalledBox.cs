using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Box;
using Shutters.Domain;
using Shutters.Infrastructure;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>
    /// The whole application as the device assembles it, reading real files on the disk of the virtual device.
    /// Only the wire is replaced: a fake module is at the other end.
    /// </summary>
    public sealed class InstalledBox : IDisposable
    {
        private static readonly string[] Paths =
        [
            @"I:\devices.json",
            @"I:\groups.json",
            @"I:\scenarios.json",
            @"I:\settings.json",
            @"I:\schedules.json",
            @"I:\technical.json",
        ];

        private const string ScheduleStatePath = @"I:\schedules.state.json";

        private readonly ServiceProvider _services;

        /// <summary>A null content means that the file does not exist.</summary>
        public InstalledBox(FakeZigbeeModule module, string? devices, string? groups, string? scenarios, string? settings, MoveWatchOptions? watch = null, string? schedules = null, IClock? clock = null, string? technical = null)
        {
            string?[] contents = [devices, groups, scenarios, settings, schedules, technical];

            foreach (string path in Paths)
            {
                if (File.Exists(path))
                {
                    Assert.SkipTest("Une configuration existe déjà : ce test l'effacerait.");
                }
            }

            try
            {
                for (int i = 0; i < Paths.Length; i++)
                {
                    if (contents[i] != null)
                    {
                        File.WriteAllText(Paths[i], contents[i]);
                    }
                }

                _services = CompositionRoot.CreateWithModule(
                    module,
                    new ZigbeeModuleLinkOptions(300, 100, 20),
                    Display,
                    new RecordingErrorLog(),
                    clock ?? new SystemClock(),
                    watch ?? new MoveWatchOptions(),
                    new ScheduleWatchOptions(20));
            }
            finally
            {
                // Everything is read at startup.
                foreach (string path in Paths)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
            }
        }

        public RecordingStatusDisplay Display { get; } = new RecordingStatusDisplay();

        /// <summary>True to simulate a power cut: the next box finds what this one wrote.</summary>
        public bool KeepsItsState { get; set; }

        public IScheduleService Schedules => (IScheduleService)_services.GetRequiredService(typeof(IScheduleService));

        public IDeviceService Devices => (IDeviceService)_services.GetRequiredService(typeof(IDeviceService));

        public IDeviceGroupService Groups =>
            (IDeviceGroupService)_services.GetRequiredService(typeof(IDeviceGroupService));

        public IScenarioService Scenarios => (IScenarioService)_services.GetRequiredService(typeof(IScenarioService));

        public IErrorMessageService Messages =>
            (IErrorMessageService)_services.GetRequiredService(typeof(IErrorMessageService));

        public void Dispose()
        {
            ((IDisposable)_services.GetRequiredService(typeof(ScheduleWatch))).Dispose();
            ((IDisposable)_services.GetRequiredService(typeof(MoveWatch))).Dispose();
            ((IDisposable)_services.GetRequiredService(typeof(IDeviceBus))).Dispose();
            ((IDisposable)_services.GetRequiredService(typeof(IDeviceService))).Dispose();
            _services.Dispose();

            if (!KeepsItsState && File.Exists(ScheduleStatePath))
            {
                File.Delete(ScheduleStatePath);
            }
        }
    }
}
