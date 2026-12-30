using Shutters.Domain.Model;

namespace Shutters.Domain
{
    public interface IShutterGroupRepository
    {
        ShutterGroup[] GetAll();

        ShutterGroup? FindByName(string name);
    }
}
