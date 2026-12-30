using System;

namespace Shutters.Domain
{
    public interface IClock
    {
        DateTime UtcNow { get; }
    }
}
