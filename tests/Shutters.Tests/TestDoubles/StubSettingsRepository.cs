using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StubSettingsRepository : ISettingsRepository
    {
        private readonly Settings _settings;

        public StubSettingsRepository(Language language, Location? location = null)
        {
            _settings = new Settings(language, HouseTimeZone.Paris, location);
        }

        public Settings Get()
        {
            return _settings;
        }
    }
}
