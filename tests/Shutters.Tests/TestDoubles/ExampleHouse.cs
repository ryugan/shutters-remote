using System;
using Shutters.Application;
using Shutters.Application.Implementations;
using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Simulation;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>The three delivered example files, connected to simulated shutters that all start at 50 %.</summary>
    public class ExampleHouse
    {
        private readonly FakeClock _clock = new();
        private readonly Device[] _devices;
        private readonly SimulatedDeviceBus _simulator;

        public ExampleHouse()
        {
            IDeviceRepository devices = new JsonDeviceRepository(
                new StubConfigurationSource(ExampleConfiguration.Devices),
                Display,
                new RecordingErrorLog(),
                TechnicalSettings.DefaultMaxDevices);
            IDeviceGroupRepository groups = new JsonDeviceGroupRepository(
                new StubConfigurationSource(ExampleConfiguration.Groups),
                devices,
                Display);
            ScenarioRepository = new JsonScenarioRepository(
                new StubConfigurationSource(ExampleConfiguration.Scenarios),
                devices,
                groups,
                Display);
            _devices = devices.GetAll();
            DeviceId[] ids = new DeviceId[_devices.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = _devices[i].Id;
            }

            _simulator = new SimulatedDeviceBus(
                _clock,
                new SimulationOptions(ids, new Position(50), TimeSpan.FromSeconds(20)));
            Bus = new SpyDeviceBus(_simulator);
            IDeviceService deviceService = new DeviceService(devices, Bus, _clock);
            Groups = new DeviceGroupService(groups, deviceService);
            Scenarios = new ScenarioService(ScenarioRepository, devices, deviceService);
        }

        public RecordingStatusDisplay Display { get; } = new RecordingStatusDisplay();

        public SpyDeviceBus Bus { get; }

        public IScenarioRepository ScenarioRepository { get; }

        public IDeviceGroupService Groups { get; }

        public IScenarioService Scenarios { get; }

        /// <summary>Real positions once the seconds have passed, in the order of the file.</summary>
        public string GetPositionsAfter(int seconds)
        {
            _clock.AdvanceSeconds(seconds);
            string positions = "";

            foreach (Device device in _devices)
            {
                positions += _simulator.ReadState(device.Id).Position.Percent.ToString() + " ";
            }

            return positions.Trim();
        }

        public void SetReachable(int index, bool isReachable)
        {
            _simulator.SetReachable(_devices[index].Id, isReachable);
        }
    }
}
