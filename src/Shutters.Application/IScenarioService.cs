using Shutters.Application.Dto;

namespace Shutters.Application
{
    public interface IScenarioService
    {
        /// <summary>Sends at most one order per shutter: its last action in the scenario wins.</summary>
        GroupCommandResultDto Run(string name);
    }
}
