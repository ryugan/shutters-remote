using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public interface IScenarioRepository
    {
        Scenario[] GetAll();

        Scenario? FindByName(string name);
    }
}
