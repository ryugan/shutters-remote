using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    public class ScenarioService : IScenarioService
    {
        private readonly IScenarioRepository _scenarios;
        private readonly IShutterRepository _shutters;
        private readonly IShutterService _shutterService;

        public ScenarioService(IScenarioRepository scenarios, IShutterRepository shutters, IShutterService shutterService)
        {
            _scenarios = scenarios ?? throw new ArgumentNullException(nameof(scenarios));
            _shutters = shutters ?? throw new ArgumentNullException(nameof(shutters));
            _shutterService = shutterService ?? throw new ArgumentNullException(nameof(shutterService));
        }

        public GroupCommandResultDto Run(string name)
        {
            Scenario scenario = _scenarios.FindByName(name) ?? throw new ScenarioNotFoundException(name);
            Shutter[] targets = FindTargets(scenario);

            return GroupCommand.Send(targets, shutter => Send(FindLastAction(scenario, shutter)!, shutter.Id));
        }

        private Shutter[] FindTargets(Scenario scenario)
        {
            Shutter[] shutters = _shutters.GetAll();
            Shutter[] targets = new Shutter[shutters.Length];
            int count = 0;

            foreach (Shutter shutter in shutters)
            {
                if (FindLastAction(scenario, shutter) != null)
                {
                    targets[count++] = shutter;
                }
            }

            Shutter[] found = new Shutter[count];
            Array.Copy(targets, found, count);

            return found;
        }

        private static ScenarioAction? FindLastAction(Scenario scenario, Shutter shutter)
        {
            for (int i = scenario.Actions.Length - 1; i >= 0; i--)
            {
                if (scenario.Actions[i].AppliesTo(shutter))
                {
                    return scenario.Actions[i];
                }
            }

            return null;
        }

        private void Send(ScenarioAction action, ShutterId id)
        {
            switch (action.Type)
            {
                case ScenarioActionType.Open:
                    _shutterService.Open(id);
                    break;
                case ScenarioActionType.Close:
                    _shutterService.Close(id);
                    break;
                case ScenarioActionType.GoTo:
                    _shutterService.GoTo(id, action.Position!);
                    break;
                case ScenarioActionType.Raise:
                    _shutterService.Raise(id, action.Step!);
                    break;
                case ScenarioActionType.Lower:
                    _shutterService.Lower(id, action.Step!);
                    break;
                default:
                    _shutterService.GoToFavorite(id);
                    break;
            }
        }
    }
}
