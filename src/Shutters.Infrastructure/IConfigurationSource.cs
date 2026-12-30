namespace Shutters.Infrastructure
{
    public interface IConfigurationSource
    {
        /// <summary>Returns null when there is no configuration.</summary>
        string? ReadText();
    }
}
