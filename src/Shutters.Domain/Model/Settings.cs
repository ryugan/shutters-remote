namespace Shutters.Domain.Model
{
    /// <summary>General settings of the box.</summary>
    public sealed class Settings
    {
        public Settings(Language language)
        {
            Language = language;
        }

        public Language Language { get; }
    }
}
