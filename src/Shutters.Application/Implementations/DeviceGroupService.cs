using System;
using Shutters.Application.Dto;
using Shutters.Domain;
using Shutters.Domain.Exceptions;
using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    /// <summary>
    /// Opening, closing and stopping each group are prepared at construction. The other orders depend on a position or
    /// a step that only comes with the call.
    /// </summary>
    public class DeviceGroupService : IDeviceGroupService
    {
        private readonly IDeviceService _deviceService;
        private readonly DeviceGroup[] _groups;

        // At the place of each group.
        private readonly PreparedCommand[] _open;
        private readonly PreparedCommand[] _close;
        private readonly PreparedCommand[] _stop;

        public DeviceGroupService(IDeviceGroupRepository groups, IDeviceService deviceService)
        {
            _groups = groups == null ? throw new ArgumentNullException(nameof(groups)) : groups.GetAll();
            _deviceService = deviceService ?? throw new ArgumentNullException(nameof(deviceService));
            _open = Prepare(DeviceOrder.Open);
            _close = Prepare(DeviceOrder.Close);
            _stop = Prepare(DeviceOrder.Stop);
        }

        public GroupCommandResultDto Open(string groupName)
        {
            return _deviceService.Send(_open[FindPlace(groupName)]);
        }

        public GroupCommandResultDto Close(string groupName)
        {
            return _deviceService.Send(_close[FindPlace(groupName)]);
        }

        public GroupCommandResultDto Stop(string groupName)
        {
            return _deviceService.Send(_stop[FindPlace(groupName)]);
        }

        public GroupCommandResultDto GoTo(string groupName, Position position)
        {
            return _deviceService.SendToEach(_groups[FindPlace(groupName)].Devices, DeviceOrder.GoTo(position));
        }

        public GroupCommandResultDto Raise(string groupName, MoveStep step)
        {
            return _deviceService.SendToEach(_groups[FindPlace(groupName)].Devices, DeviceOrder.Raise(step));
        }

        public GroupCommandResultDto Lower(string groupName, MoveStep step)
        {
            return _deviceService.SendToEach(_groups[FindPlace(groupName)].Devices, DeviceOrder.Lower(step));
        }

        private PreparedCommand[] Prepare(DeviceOrder order)
        {
            PreparedCommand[] commands = new PreparedCommand[_groups.Length];

            for (int i = 0; i < commands.Length; i++)
            {
                commands[i] = _deviceService.Prepare(_groups[i].Devices, order);
            }

            return commands;
        }

        private int FindPlace(string groupName)
        {
            for (int i = 0; i < _groups.Length; i++)
            {
                if (_groups[i].Name == groupName)
                {
                    return i;
                }
            }

            throw new DeviceGroupNotFoundException(groupName);
        }
    }
}
