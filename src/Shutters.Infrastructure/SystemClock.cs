using System;
using Shutters.Domain;

namespace Shutters.Infrastructure
{
    public class SystemClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
