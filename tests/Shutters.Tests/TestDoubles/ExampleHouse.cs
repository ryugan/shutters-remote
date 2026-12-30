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
        private readonly FakeClock _clock = new FakeClock();
        private readonly Shutter[] _shutters;
        private readonly SimulatedShutterBus _simulator;

        public ExampleHouse()
        {
            IShutterRepository shutters = new JsonShutterRepository(
                new StubConfigurationSource(ExampleConfiguration.Shutters),
                Display);
            IShutterGroupRepository groups = new JsonShutterGroupRepository(
                new StubConfigurationSource(ExampleConfiguration.Groups),
                shutters,
                Display);
            ScenarioRepository = new JsonScenarioRepository(
                new StubConfigurationSource(ExampleConfiguration.Scenarios),
                shutters,
                groups,
                Display);
            _shutters = shutters.GetAll();
            ShutterId[] ids = new ShutterId[_shutters.Length];

            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = _shutters[i].Id;
            }

            _simulator = new SimulatedShutterBus(
                _clock,
                new SimulationOptions(ids, new Position(50), TimeSpan.FromSeconds(20)));
            Bus = new SpyShutterBus(_simulator);
            IShutterService shutterService = new ShutterService(shutters, Bus);
            Groups = new ShutterGroupService(groups, shutterService);
            Scenarios = new ScenarioService(ScenarioRepository, shutters, shutterService);
        }

        public RecordingStatusDisplay Display { get; } = new RecordingStatusDisplay();

        public SpyShutterBus Bus { get; }

        public IScenarioRepository ScenarioRepository { get; }

        public IShutterGroupService Groups { get; }

        public IScenarioService Scenarios { get; }

        /// <summary>Real positions once the seconds have passed, in the order of the file.</summary>
        public string GetPositionsAfter(int seconds)
        {
            _clock.AdvanceSeconds(seconds);
            string positions = "";

            foreach (Shutter shutter in _shutters)
            {
                positions += _simulator.ReadState(shutter.Id).Position.Percent.ToString() + " ";
            }

            return positions.Trim();
        }

        public void SetReachable(int index, bool isReachable)
        {
            _simulator.SetReachable(_shutters[index].Id, isReachable);
        }
    }
}
