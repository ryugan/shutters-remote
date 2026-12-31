using System;
using Shutters.Domain;
using Shutters.Domain.Model;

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
            _display.ShowMessage(LogLevel.Information, nameof(StatusService), "Hello World");
        }
    }
}
