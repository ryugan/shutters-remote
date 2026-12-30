namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Delays in milliseconds. The default ones are those of the protocol, to be measured on hardware.</summary>
    public sealed class ZigbeeModuleLinkOptions
    {
        public ZigbeeModuleLinkOptions(int replyTimeout = 4000, int helloTimeout = 1000, int retryDelay = 1000)
        {
            ReplyTimeout = replyTimeout;
            HelloTimeout = helloTimeout;
            RetryDelay = retryDelay;
        }

        public int ReplyTimeout { get; }

        public int HelloTimeout { get; }

        /// <summary>Pause after a HELLO without an answer.</summary>
        public int RetryDelay { get; }
    }
}
