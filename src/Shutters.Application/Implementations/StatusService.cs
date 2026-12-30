using System;
using Shutters.Domain;

namespace Shutters.Application.Implementations
{
    public class StatusService : IStatusService
    {
        private readonly IStatusDisplay _display;

        public StatusService(IStatusDisplay display)
        {
            _display = display ?? throw new ArgumentNullException(nameof(display));
        }

        public void ShowStartup()
        {
            _display.ShowMessage("Hello World");
        }
    }
}
