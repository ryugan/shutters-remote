using Shutters.Domain.Model;

namespace Shutters.Domain
{
    /// <summary>Shows what the box does, to follow it and to find out what went wrong.</summary>
    public interface IStatusDisplay
    {
        /// <summary>When false, the messages of the level "Debug" are not shown.</summary>
        bool ShowsDetails { get; set; }

        /// <param name="source">Class that speaks, written with "nameof".</param>
        void ShowMessage(LogLevel level, string source, string message);
    }
}
