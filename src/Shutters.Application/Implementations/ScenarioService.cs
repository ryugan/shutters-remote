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
            Shutter[] shutters = _shutters.GetAll();
            Shutter[] unreachable = new Shutter[shutters.Length];
            int requestedCount = 0;
            int unreachableCount = 0;

            foreach (Shutter shutter in shutters)
            {
                ScenarioAction? action = FindLastAction(scenario, shutter);

                if (action == null)
                {
                    continue;
                }

                requestedCount++;

                try
                {
                    Send(action, shutter.Id);
                }
                catch (ShutterUnreachableException)
                {
                    unreachable[unreachableCount++] = shutter;
                }
            }

            Shutter[] reported = new Shutter[unreachableCount];
            Array.Copy(unreachable, reported, unreachableCount);

            return new GroupCommandResultDto(requestedCount, reported);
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
                default:
                    _shutterService.GoToFavorite(id);
                    break;
            }
        }
    }
}
