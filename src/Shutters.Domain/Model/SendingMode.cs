namespace Shutters.Domain.Model
{
    /// <summary>How an order for several devices leaves. None is tested on hardware.</summary>
    public enum SendingMode
    {
        /// <summary>The file asks for a mode that does not exist: the default one is used.</summary>
        Unknown,

        /// <summary>Each order waits for the answer to the previous one.</summary>
        OneByOne,

        /// <summary>Several orders wait for their answer at the same time.</summary>
        SeveralAtOnce,

        /// <summary>One message for all, when the devices form a group of the network.</summary>
        Group,
    }
}
