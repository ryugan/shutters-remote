using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>Configuration of the devices, not their state.</summary>
    public interface IDeviceRepository
    {
        Device[] GetAll();

        Device? FindById(DeviceId id);

        Device? FindByName(string name);

        /// <summary>True for a name of the file that was left out: one too many, or a type this version does not know.</summary>
        bool IsIgnored(string name);
    }
}
