using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    public class ShutterGroupService : IShutterGroupService
    {
        private readonly IShutterGroupRepository _groups;
        private readonly IShutterService _shutterService;

        public ShutterGroupService(IShutterGroupRepository groups, IShutterService shutterService)
        {
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));
            _shutterService = shutterService ?? throw new ArgumentNullException(nameof(shutterService));
        }

        public GroupCommandResultDto Open(string groupName)
        {
            return GroupCommand.Send(GetShutters(groupName), shutter => _shutterService.Open(shutter.Id));
        }

        public GroupCommandResultDto Close(string groupName)
        {
            return GroupCommand.Send(GetShutters(groupName), shutter => _shutterService.Close(shutter.Id));
        }

        public GroupCommandResultDto Stop(string groupName)
        {
            return GroupCommand.Send(GetShutters(groupName), shutter => _shutterService.Stop(shutter.Id));
        }

        public GroupCommandResultDto GoTo(string groupName, Position position)
        {
            return GroupCommand.Send(GetShutters(groupName), shutter => _shutterService.GoTo(shutter.Id, position));
        }

        public GroupCommandResultDto Raise(string groupName, MoveStep step)
        {
            return GroupCommand.Send(GetShutters(groupName), shutter => _shutterService.Raise(shutter.Id, step));
        }

        public GroupCommandResultDto Lower(string groupName, MoveStep step)
        {
            return GroupCommand.Send(GetShutters(groupName), shutter => _shutterService.Lower(shutter.Id, step));
        }

        private Shutter[] GetShutters(string groupName)
        {
            ShutterGroup group = _groups.FindByName(groupName) ?? throw new ShutterGroupNotFoundException(groupName);

            return group.Shutters;
        }
    }
}
