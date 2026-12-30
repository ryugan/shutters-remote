using Shutters.Application;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>French only knows the unreachable shutter, English also knows the fault, and nobody knows the rest.</summary>
    public class StubErrorTexts : IErrorTexts
    {
        public string? Find(Language language, ErrorCode code, string name)
        {
            if (code == ErrorCode.Unexpected)
            {
                return language == Language.English ? "Unexpected" : null;
            }

            if (code == ErrorCode.ShutterUnreachable)
            {
                return language == Language.English ? name + " unreachable" : name + " injoignable";
            }

            return code == ErrorCode.ShutterFault && language == Language.English ? name + " fault" : null;
        }

        /// <summary>Only English has this sentence.</summary>
        public string? FindBlocked(Language language, ShutterBlockedEventArgs blocked)
        {
            return language == Language.English ? blocked.Shutter.Name + " blocked" : null;
        }
    }
}
