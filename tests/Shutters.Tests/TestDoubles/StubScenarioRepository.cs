using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StubScenarioRepository : IScenarioRepository
    {
        private readonly Scenario _scenario;

        public StubScenarioRepository(Scenario scenario)
        {
            _scenario = scenario;
        }

        public Scenario[] GetAll()
        {
            return new Scenario[] { _scenario };
        }

        public Scenario? FindByName(string name)
        {
            return name == _scenario.Name ? _scenario : null;
        }
    }
}
