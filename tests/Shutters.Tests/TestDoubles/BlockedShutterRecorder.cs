using Shutters.Application;

namespace Shutters.Tests.TestDoubles
{
    /// <summary>Notes the shutters reported as blocked.</summary>
    public class BlockedShutterRecorder
    {
        public BlockedShutterRecorder(IShutterService service)
        {
            service.ShutterBlocked += (sender, e) =>
                Alerts += e.Shutter.Name + " " + e.StoppedAt.Percent.ToString() + "/" + e.Target.Percent.ToString() + (e.HasMoved ? "" : " never moved") + ", ";
        }

        /// <summary>For example "Bedroom 40/0, ": stopped at 40 instead of 0. "Bedroom 100/0 never moved, " when it did not start.</summary>
        public string Alerts { get; private set; } = "";
    }
}
