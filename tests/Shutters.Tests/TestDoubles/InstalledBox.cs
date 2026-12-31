using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using nanoFramework.TestFramework;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Device;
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
            @"I:\shutters.json",
            @"I:\groups.json",
            @"I:\scenarios.json",
            @"I:\settings.json",
            @"I:\schedules.json",
        ];

        private const string ScheduleStatePath = @"I:\schedules.state.json";

        private readonly ServiceProvider _services;

        /// <summary>A null content means that the file does not exist.</summary>
        public InstalledBox(FakeZigbeeModule module, string? shutters, string? groups, string? scenarios, string? settings, MoveWatchOptions? watch = null, string? schedules = null, IClock? clock = null)
        {
            string?[] contents = [shutters, groups, scenarios, settings, schedules];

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

        public IShutterService Shutters => (IShutterService)_services.GetRequiredService(typeof(IShutterService));

        public IShutterGroupService Groups =>
            (IShutterGroupService)_services.GetRequiredService(typeof(IShutterGroupService));

        public IScenarioService Scenarios => (IScenarioService)_services.GetRequiredService(typeof(IScenarioService));

        public IErrorMessageService Messages =>
            (IErrorMessageService)_services.GetRequiredService(typeof(IErrorMessageService));

        public void Dispose()
        {
            ((IDisposable)_services.GetRequiredService(typeof(ScheduleWatch))).Dispose();
            ((IDisposable)_services.GetRequiredService(typeof(MoveWatch))).Dispose();
            ((IDisposable)_services.GetRequiredService(typeof(IShutterBus))).Dispose();
            _services.Dispose();

            if (!KeepsItsState && File.Exists(ScheduleStatePath))
            {
                File.Delete(ScheduleStatePath);
            }
        }
    }
}
