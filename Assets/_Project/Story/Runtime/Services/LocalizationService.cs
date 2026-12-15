using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Story.Domain;

namespace HollowBelow.Story
{
    /// <summary>
    /// <see cref="ILocalizationService"/> implementation (ADR-013). Strings come from the story content
    /// (UI tables, script lines/choices, document titles/bodies). Language is the setting <c>loc.language</c>
    /// ("de" | "en"); changes through <see cref="SetLanguage"/> or the options menu publish <see cref="LanguageChanged"/>.
    /// Fallback (SCRIPT_FORMAT §4): selected language → English → German → visible placeholder "⟦key⟧" plus one warning per key.
    /// Lookups do not allocate (placeholders are cached).
    /// </summary>
    public sealed class LocalizationService : ILocalizationService, IInitializable, IDisposable
    {
        private const string PlaceholderOpen = "⟦";
        private const string PlaceholderClose = "⟧";

        private readonly IServiceRegistry _services;
        private readonly IEventBus _eventBus;
        private readonly Dictionary<string, string> _missing = new Dictionary<string, string>(StringComparer.Ordinal);
        private LocalizationTable _table = new LocalizationTable();
        private ISettingsService _settings;
        private IDisposable _settingSubscription;
        private string _language = LocalizationTable.German;

        public LocalizationService(IServiceRegistry services, IEventBus eventBus)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public string CurrentLanguage => _language;

        /// <summary>The underlying table (read-only use: validation, debug tools).</summary>
        public LocalizationTable Table => _table;

        public void Initialize()
        {
            if (_services.TryResolve(out StoryContentService content))
            {
                _table = content.Database.Localization;
            }
            else
            {
                Log.Error(StoryLog.Channel, "StoryContentService missing: localization table is empty.");
            }

            _services.TryResolve(out _settings);
            _language = ReadLanguageSetting();
            _settingSubscription = _eventBus.Subscribe<SettingChanged>(OnSettingChanged);
        }

        public void Dispose()
        {
            _settingSubscription?.Dispose();
            _settingSubscription = null;
        }

        public string Get(string key)
        {
            if (TryGet(key, out string value))
            {
                return value;
            }

            string safeKey = key ?? string.Empty;
            if (_missing.TryGetValue(safeKey, out string placeholder))
            {
                return placeholder;
            }

            placeholder = PlaceholderOpen + safeKey + PlaceholderClose;
            _missing.Add(safeKey, placeholder);
            Log.Warning(StoryLog.Channel, "Missing localization key '" + safeKey + "' (language " + _language + ").");
            return placeholder;
        }

        public bool TryGet(string key, out string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                value = null;
                return false;
            }

            return _table.TryGet(_language, key, out value);
        }

        public bool SetLanguage(string languageCode)
        {
            if (!LocalizationTable.IsSupported(languageCode))
            {
                Log.Warning(StoryLog.Channel, "Unsupported language '" + languageCode + "' (supported: de, en).");
                return false;
            }

            _settings?.SetString(SettingKeys.Language, languageCode); // May re-enter through SettingChanged; ApplyLanguage is idempotent.
            ApplyLanguage(languageCode);
            return true;
        }

        private void ApplyLanguage(string languageCode)
        {
            if (string.Equals(_language, languageCode, StringComparison.Ordinal))
            {
                return;
            }

            _language = languageCode;
            _eventBus.Publish(new LanguageChanged(languageCode));
        }

        private void OnSettingChanged(SettingChanged evt)
        {
            if (!string.Equals(evt.Key, SettingKeys.Language, StringComparison.Ordinal))
            {
                return;
            }

            ApplyLanguage(ReadLanguageSetting());
        }

        private string ReadLanguageSetting()
        {
            string fallback = LocalizationTable.German;
            if (SettingKeys.TryGet(SettingKeys.Language, out SettingDefinition definition) && LocalizationTable.IsSupported(definition.DefaultString))
            {
                fallback = definition.DefaultString;
            }

            if (_settings == null)
            {
                return fallback;
            }

            string stored = _settings.GetString(SettingKeys.Language, fallback);
            if (LocalizationTable.IsSupported(stored))
            {
                return stored;
            }

            Log.Warning(StoryLog.Channel, "Setting " + SettingKeys.Language + " has unsupported value '" + stored + "', using '" + fallback + "'.");
            return fallback;
        }
    }
}
