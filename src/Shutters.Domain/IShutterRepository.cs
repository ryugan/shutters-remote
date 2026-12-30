using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>Configuration of the shutters, not their state.</summary>
    public interface IShutterRepository
    {
        Shutter[] GetAll();

        Shutter? FindById(ShutterId id);

        Shutter? FindByName(string name);
    }
}
