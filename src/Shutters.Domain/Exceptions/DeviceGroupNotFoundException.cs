using Shutters.Domain.Model;

namespace Shutters.Domain.Exceptions
{
    public class DeviceGroupNotFoundException : DeviceErrorException
    {
        public DeviceGroupNotFoundException(string name)
            : base(ErrorCode.GroupNotFound, name, "Le groupe « " + name + " » n'est pas configuré.")
        {
        }
    }
}
