using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public interface IDeviceGroupRepository
    {
        DeviceGroup[] GetAll();

        DeviceGroup? FindByName(string name);
    }
}
