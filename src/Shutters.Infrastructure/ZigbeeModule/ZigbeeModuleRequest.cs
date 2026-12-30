using Shutters.Domain.Model;

namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>The request in progress, and its answer once received.</summary>
    internal sealed class ZigbeeModuleRequest
    {
        public ZigbeeModuleRequest(int number, string replyType, ShutterId? shutterId)
        {
            Number = number;
            ReplyType = replyType;
            ShutterId = shutterId;
        }

        public int Number { get; }

        public string ReplyType { get; }

        /// <summary>Null for a request that concerns no shutter.</summary>
        public ShutterId? ShutterId { get; }

        public bool HasReply { get; set; }

        public bool IsRefused { get; set; }

        /// <summary>Only when refused.</summary>
        public ErrorCode Error { get; set; }
    }
}
