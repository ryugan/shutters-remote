using Shutters.Domain;
using Shutters.Domain.Model;
using Shutters.Infrastructure;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Some shutters, and the name of one that was left out.</summary>
    public class LimitedDeviceRepository : IDeviceRepository
    {
        private readonly InMemoryDeviceRepository _devices;
        private readonly string _ignored;

        public LimitedDeviceRepository(string ignored, Device device)
        {
            _ignored = ignored;
            _devices = new InMemoryDeviceRepository([device]);
        }

        public Device[] GetAll()
        {
            return _devices.GetAll();
        }

        public Device? FindById(DeviceId id)
        {
            return _devices.FindById(id);
        }

        public Device? FindByName(string name)
        {
            return _devices.FindByName(name);
        }

        public bool IsIgnored(string name)
        {
            return name == _ignored;
        }
    }
}
