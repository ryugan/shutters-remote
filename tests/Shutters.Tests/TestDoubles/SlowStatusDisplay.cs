using System.Threading;
using Shutters.Domain;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Takes its time, so that another thread arrives meanwhile, and notes whether one did.</summary>
    public class SlowStatusDisplay : IStatusDisplay
    {
        private bool _isBusy;

        public bool WasCalledByTwoThreadsAtOnce { get; private set; }

        public void ShowMessage(string message)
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
