using System;
using System.IO;

namespace Shutters.Infrastructure
{
    /// <summary>Reads one configuration file from the internal storage of the device.</summary>
    public class FileConfigurationSource : IConfigurationSource
    {
        private readonly string _path;

        public FileConfigurationSource(string path)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
        }

        public string? ReadText()
        {
            return File.Exists(_path) ? File.ReadAllText(_path) : null;
        }
    }
}
