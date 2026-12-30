using Shutters.Application.Dto;
using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>Acts on the shutters of a named group, such as a floor.</summary>
    public interface IShutterGroupService
    {
        GroupCommandResultDto Open(string groupName);

        GroupCommandResultDto Close(string groupName);

        GroupCommandResultDto Stop(string groupName);

        GroupCommandResultDto GoTo(string groupName, Position position);

        /// <summary>Each shutter moves from its own position.</summary>
        GroupCommandResultDto Raise(string groupName, MoveStep step);

        /// <summary>Each shutter moves from its own position.</summary>
        GroupCommandResultDto Lower(string groupName, MoveStep step);
    }
}
