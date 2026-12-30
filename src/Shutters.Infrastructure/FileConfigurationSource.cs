using System.IO;

namespace Shutters.Infrastructure
{
    /// <summary>Reads the configuration from the internal storage of the device.</summary>
    public class FileConfigurationSource : IConfigurationSource
    {
        private const string Path = @"I:\shutters.json";

        public string? ReadText()
        {
            return File.Exists(Path) ? File.ReadAllText(Path) : null;
        }
    }
}
