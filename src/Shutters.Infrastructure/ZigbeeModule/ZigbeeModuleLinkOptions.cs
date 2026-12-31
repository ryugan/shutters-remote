namespace Shutters.Infrastructure.ZigbeeModule
{
    /// <summary>Delays in milliseconds. The default ones are those of the protocol, to be measured on hardware.</summary>
    public sealed class ZigbeeModuleLinkOptions
    {
        public ZigbeeModuleLinkOptions(int replyTimeout = 4000, int helloTimeout = 1000, int retryDelay = 1000, int silentDeviceDelay = 5000, int scanTimeout = 60000)
        {
            ReplyTimeout = replyTimeout;
            HelloTimeout = helloTimeout;
            RetryDelay = retryDelay;
            SilentDeviceDelay = silentDeviceDelay;
            ScanTimeout = scanTimeout;
        }

        public int ReplyTimeout { get; }

        public int HelloTimeout { get; }

        /// <summary>Pause after a HELLO without an answer.</summary>
        public int RetryDelay { get; }

        /// <summary>
        /// Pause before asking a silent device again at startup: the module does not know the motors yet at first.
        /// </summary>
        public int SilentDeviceDelay { get; }

        public int ScanTimeout { get; }
    }
}
