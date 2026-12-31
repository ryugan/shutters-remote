using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>A request in progress, and its answer once received.</summary>
    internal sealed class ZigbeeModuleRequest
    {
        public ZigbeeModuleRequest(int number, string replyType, DeviceId? deviceId)
        {
            Number = number;
            ReplyType = replyType;
            DeviceId = deviceId;
        }

        public int Number { get; }

        public string ReplyType { get; }

        /// <summary>Null for a request whose answer comes from no device: the module itself, or a group.</summary>
        public DeviceId? DeviceId { get; }

        public bool HasReply { get; set; }

        public bool IsRefused { get; set; }

        /// <summary>Only when refused.</summary>
        public ErrorCode Error { get; set; }
    }
}
