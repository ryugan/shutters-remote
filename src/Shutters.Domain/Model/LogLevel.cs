namespace Shutters.Domain.Model
{
    /// <summary>
    /// The levels of Microsoft.Extensions.Logging, with the same names and values, from the least to the most serious.
    /// "Trace" and "None" are missing: nothing needs them.
    /// </summary>
    public enum LogLevel
    {
        /// <summary>Details to understand a problem, such as each message of the Zigbee module.</summary>
        Debug = 1,

        /// <summary>What the box normally does.</summary>
        Information = 2,

        /// <summary>Something is wrong, but was expected and handled: a silent device, a refused entry.</summary>
        Warning = 3,

        /// <summary>Something that nobody expected, and the rest goes on.</summary>
        Error = 4,

        /// <summary>The program stops.</summary>
        Critical = 5
    }
}
