using Shutters.Domain.Model;

namespace Shutters.Application
{
    /// <summary>Sentences that explain an error, one per language and cause.</summary>
    public interface IErrorTexts
    {
        /// <summary>Returns null when this language has no sentence for this cause.</summary>
        string? Find(Language language, ErrorCode code, string name);

        /// <summary>Returns null when this language has no sentence for a blocked shutter.</summary>
        string? FindBlocked(Language language, ShutterBlockedEventArgs blocked);
    }
}
