using System.Threading;
using Shutters.Domain;
using Shutters.Domain.Model;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Takes its time, so that another thread arrives meanwhile, and notes whether one did.</summary>
    public class SlowStatusDisplay : IStatusDisplay
    {
        private bool _isBusy;

        public bool WasCalledByTwoThreadsAtOnce { get; private set; }

        public bool ShowsDetails { get; set; }

        public void ShowMessage(LogLevel level, string source, string message)
        {
            if (_isBusy)
            {
                WasCalledByTwoThreadsAtOnce = true;
            }

            _isBusy = true;
            Thread.Sleep(5);
            _isBusy = false;
        }
    }
}
