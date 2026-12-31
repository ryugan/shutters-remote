using System;
using Shutters.Application;
using Shutters.Application.Dto;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Notes the scenarios run, and fails like a bug on the one chosen by the test.</summary>
    public class RecordingScenarioService : IScenarioService
    {
        public string Names { get; private set; } = "";

        public string? BrokenScenario { get; set; }

        public GroupCommandResultDto Run(string name)
        {
            Names += name + ", ";

            return name == BrokenScenario
                ? throw new InvalidOperationException("bogue")
                : new GroupCommandResultDto(1, []);
        }
    }
}
