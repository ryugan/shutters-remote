using System;

namespace Shutters.Domain.Exceptions
{
    public class ScenarioNotFoundException : Exception
    {
        public ScenarioNotFoundException(string name)
            : base("Le scénario « " + name + " » n'est pas configuré.")
        {
        }
    }
}
