using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    public class StubShutterGroupRepository : IShutterGroupRepository
    {
        private readonly ShutterGroup _group;

        public StubShutterGroupRepository(ShutterGroup group)
        {
            _group = group;
        }

        public ShutterGroup[] GetAll()
        {
            return new ShutterGroup[] { _group };
        }

        public ShutterGroup? FindByName(string name)
        {
            return name == _group.Name ? _group : null;
        }
    }
}
