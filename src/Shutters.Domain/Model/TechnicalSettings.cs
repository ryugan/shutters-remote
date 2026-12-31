namespace Shutters.Domain.Model
{
    /// <summary>Settings that a house does not need to change.</summary>
    public sealed class TechnicalSettings
    {
        /// <summary>
        /// The most that was tested, on the emulated chip only. The tables of the Zigbee module have to follow: they hold
        /// 64 devices by default.
        /// </summary>
        public const int DefaultMaxDevices = 200;

        public const int Unlimited = int.MaxValue;

        /// <summary>Also used for a mode that does not exist. To be chosen again after the trial on real shutters.</summary>
        public const SendingMode DefaultSendingMode = SendingMode.OneByOne;

        public TechnicalSettings(int maxDevices = DefaultMaxDevices, bool isDebug = false, SendingMode sendingMode = DefaultSendingMode)
        {
            MaxDevices = maxDevices;
            IsDebug = isDebug;
            SendingMode = sendingMode;
        }

        /// <summary>The next ones of the file are ignored.</summary>
        public int MaxDevices { get; }

        /// <summary>Traces the details, and what the program uses of the chip.</summary>
        public bool IsDebug { get; }

        /// <summary>Unknown when the file asks for a mode that does not exist.</summary>
        public SendingMode SendingMode { get; }
    }
}
