using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Everything is found at construction: which device each scenario moves, and with which order. The configuration
    /// only changes at a restart.
    /// </summary>
    public class ScenarioService : IScenarioService
    {
        private readonly IDeviceService _deviceService;
        private readonly Scenario[] _scenarios;

        // At the place of each scenario.
        private readonly PreparedCommand[] _commands;

        public ScenarioService(IScenarioRepository scenarios, IDeviceRepository devices, IDeviceService deviceService)
        {
            _scenarios = scenarios == null ? throw new ArgumentNullException(nameof(scenarios)) : scenarios.GetAll();
            Device[] house = devices == null ? throw new ArgumentNullException(nameof(devices)) : devices.GetAll();
            _deviceService = deviceService ?? throw new ArgumentNullException(nameof(deviceService));
            DeviceIndex index = DeviceIndex.Of(house);
            _commands = new PreparedCommand[_scenarios.Length];

            for (int i = 0; i < _commands.Length; i++)
            {
                _commands[i] = Prepare(_scenarios[i], house, index);
            }
        }

        public GroupCommandResultDto Run(string name)
        {
            for (int i = 0; i < _scenarios.Length; i++)
            {
                if (_scenarios[i].Name == name)
                {
                    return _deviceService.Send(_commands[i]);
                }
            }

            throw new ScenarioNotFoundException(name);
        }

        private PreparedCommand Prepare(Scenario scenario, Device[] house, DeviceIndex index)
        {
            ScenarioAction?[] lastActions = FindLastActions(scenario, house, index);
            int count = Count(lastActions);
            Device[] targets = new Device[count];
            DeviceOrder[] orders = new DeviceOrder[count];
            count = 0;

            for (int i = 0; i < lastActions.Length; i++)
            {
                ScenarioAction? action = lastActions[i];

                if (action != null)
                {
                    targets[count] = house[i];
                    orders[count++] = action.Order;
                }
            }

            return _deviceService.Prepare(targets, orders);
        }

        /// <summary>At the place of each device. Null for a device that has nothing to do.</summary>
        private static ScenarioAction?[] FindLastActions(Scenario scenario, Device[] house, DeviceIndex index)
        {
            ScenarioAction?[] lastActions = new ScenarioAction?[house.Length];

            foreach (ScenarioAction action in scenario.Actions)
            {
                foreach (Device target in action.Targets ?? house)
                {
                    int place = index.Find(target.Id);

                    if (place >= 0 && action.CanMove(house[place]))
                    {
                        lastActions[place] = action;
                    }
                }
            }

            return lastActions;
        }

        private static int Count(ScenarioAction?[] actions)
        {
            int count = 0;

            foreach (ScenarioAction? action in actions)
            {
                count += action != null ? 1 : 0;
            }

            return count;
        }
    }
}
