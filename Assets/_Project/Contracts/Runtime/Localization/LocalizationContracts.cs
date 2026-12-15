namespace HollowBelow.Contracts.Localization
{
    /// <summary>
    /// String table lookup. Languages: "de", "en" (ISO 639-1). Keys: "ui.*", "item.*", "doc.*", "sub.*" ...
    /// Implemented by story-audio. Missing keys return the key itself wrapped in brackets and log once.
    /// </summary>
    public interface ILocalizationService
    {
        string CurrentLanguage { get; }

        string Get(string key);

        bool TryGet(string key, out string value);

        /// <summary>Returns false for unsupported language codes.</summary>
        bool SetLanguage(string languageCode);
    }

    public readonly struct LanguageChanged
    {
        public LanguageChanged(string languageCode)
        {
            LanguageCode = languageCode ?? string.Empty;
        }

        public string LanguageCode { get; }
    }
}
