using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class ScenarioNotFoundException : DeviceErrorException
    {
        public ScenarioNotFoundException(string name)
            : base(ErrorCode.ScenarioNotFound, name, "Le scénario « " + name + " » n'est pas configuré.")
        {
        }
    }
}
