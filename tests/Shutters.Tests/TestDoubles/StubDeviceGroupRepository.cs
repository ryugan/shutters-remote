using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StubDeviceGroupRepository : IDeviceGroupRepository
    {
        private readonly DeviceGroup _group;

        public StubDeviceGroupRepository(DeviceGroup group)
        {
            _group = group;
        }

        public DeviceGroup[] GetAll()
        {
            return [_group];
        }

        public DeviceGroup? FindByName(string name)
        {
            return name == _group.Name ? _group : null;
        }
    }
}
