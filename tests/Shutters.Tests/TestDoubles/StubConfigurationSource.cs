using Shutters.Infrastructure;

namespace Shutters.Tests.TestDoubles
{
    public class StubConfigurationSource : IConfigurationSource
    {
        private readonly string? _text;

        public StubConfigurationSource(string? text)
        {
            _text = text;
        }

        public string? ReadText()
        {
            return _text;
        }
    }
}
