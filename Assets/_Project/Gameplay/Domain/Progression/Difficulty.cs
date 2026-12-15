using System;
using HollowBelow.Core.Events;
using HollowBelow.Core.Settings;

namespace HollowBelow.Gameplay.Progression
{
    /// <summary>Matches the int values of the setting "game.difficulty" (Contracts SettingKeys.Difficulty).</summary>
    public enum DifficultyLevel
    {
        Story = 0,
        Standard = 1,
        Hard = 2
    }

    /// <summary>All gameplay numbers that change with difficulty. AI and gameplay read them through <see cref="IDifficultyService"/>.</summary>
    public sealed class DifficultyProfile
    {
        public DifficultyLevel Level { get; private set; }

        /// <summary>Multiplier for all damage the player takes.</summary>
        public float DamageTakenMultiplier { get; private set; }

        /// <summary>Health fraction natural regeneration can reach (0 = no regeneration).</summary>
        public float HealthRegenCap01 { get; private set; }

        public float HealthRegenDelaySeconds { get; private set; }

        public float HealthRegenPerSecond { get; private set; }

        public float BleedingMultiplier { get; private set; }

        public float BatteryDrainMultiplier { get; private set; }

        /// <summary>Scales enemy sight/hearing ranges.</summary>
        public float EnemyPerceptionMultiplier { get; private set; }

        public float EnemySpeedMultiplier { get; private set; }

        /// <summary>Scales how long enemies keep searching before giving up.</summary>
        public float EnemySearchDurationMultiplier { get; private set; }

        /// <summary>Probability that a searching enemy inspects a nearby hiding spot it did not see the player enter.</summary>
        public float HidingSpotCheckChance { get; private set; }

        /// <summary>Manual saves consume <see cref="ManualSaveItemId"/>.</summary>
        public bool ManualSaveRequiresItem { get; private set; }

        public string ManualSaveItemId { get; private set; }

        /// <summary>Keypad lockout after repeated wrong codes (0 = none).</summary>
        public float KeypadLockoutSeconds { get; private set; }

        public float AutosaveMinIntervalSeconds { get; private set; }

        public static DifficultyProfile For(DifficultyLevel level)
        {
            switch (level)
            {
                case DifficultyLevel.Story:
                    return new DifficultyProfile
                    {
                        Level = level,
                        DamageTakenMultiplier = 0.6f,
                        HealthRegenCap01 = 0.6f,
                        HealthRegenDelaySeconds = 6f,
                        HealthRegenPerSecond = 3f,
                        BleedingMultiplier = 0.6f,
                        BatteryDrainMultiplier = 0.75f,
                        EnemyPerceptionMultiplier = 0.75f,
                        EnemySpeedMultiplier = 0.9f,
                        EnemySearchDurationMultiplier = 0.7f,
                        HidingSpotCheckChance = 0.3f,
                        ManualSaveRequiresItem = false,
                        ManualSaveItemId = string.Empty,
                        KeypadLockoutSeconds = 0f,
                        AutosaveMinIntervalSeconds = 60f
                    };
                case DifficultyLevel.Hard:
                    return new DifficultyProfile
                    {
                        Level = level,
                        DamageTakenMultiplier = 1.35f,
                        HealthRegenCap01 = 0f,
                        HealthRegenDelaySeconds = float.PositiveInfinity,
                        HealthRegenPerSecond = 0f,
                        BleedingMultiplier = 1.3f,
                        BatteryDrainMultiplier = 1.2f,
                        EnemyPerceptionMultiplier = 1.2f,
                        EnemySpeedMultiplier = 1.06f,
                        EnemySearchDurationMultiplier = 1.4f,
                        HidingSpotCheckChance = 0.7f,
                        ManualSaveRequiresItem = true,
                        ManualSaveItemId = Items.ItemIds.TapeReel,
                        KeypadLockoutSeconds = 20f,
                        AutosaveMinIntervalSeconds = 180f
                    };
                default:
                    return new DifficultyProfile
                    {
                        Level = DifficultyLevel.Standard,
                        DamageTakenMultiplier = 1f,
                        HealthRegenCap01 = 0.35f,
                        HealthRegenDelaySeconds = 9f,
                        HealthRegenPerSecond = 2f,
                        BleedingMultiplier = 1f,
                        BatteryDrainMultiplier = 1f,
                        EnemyPerceptionMultiplier = 1f,
                        EnemySpeedMultiplier = 1f,
                        EnemySearchDurationMultiplier = 1f,
                        HidingSpotCheckChance = 0.5f,
                        ManualSaveRequiresItem = false,
                        ManualSaveItemId = string.Empty,
                        KeypadLockoutSeconds = 0f,
                        AutosaveMinIntervalSeconds = 90f
                    };
            }
        }
    }

    public readonly struct DifficultyChanged
    {
        public DifficultyChanged(DifficultyLevel level)
        {
            Level = level;
        }

        public DifficultyLevel Level { get; }
    }

    public interface IDifficultyService
    {
        DifficultyProfile Current { get; }

        void SetLevel(DifficultyLevel level);
    }

    /// <summary>
    /// Holds the active difficulty. Initialized from the settings key (menu default) and overridden by the
    /// progression save section when a game is loaded, so each save keeps the difficulty it was started with.
    /// </summary>
    public sealed class DifficultyService : IDifficultyService, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IDisposable _settingSubscription;
        private readonly ISettingsService _settings;
        private readonly string _settingKey;

        /// <param name="settingKey">Settings key of the menu difficulty (Runtime passes Contracts SettingKeys.Difficulty).</param>
        public DifficultyService(IEventBus eventBus, ISettingsService settings, string settingKey = DefaultSettingKey)
        {
            _eventBus = eventBus;
            _settings = settings;
            _settingKey = string.IsNullOrEmpty(settingKey) ? DefaultSettingKey : settingKey;
            int stored = settings != null ? settings.GetInt(_settingKey, (int)DifficultyLevel.Standard) : (int)DifficultyLevel.Standard;
            Current = DifficultyProfile.For(Sanitize(stored));
            if (eventBus != null && settings != null)
            {
                _settingSubscription = eventBus.Subscribe<SettingChanged>(OnSettingChanged);
            }
        }

        /// <summary>Same value as Contracts SettingKeys.Difficulty (verified by an EditMode test in the Runtime layer).</summary>
        public const string DefaultSettingKey = "game.difficulty";

        public DifficultyProfile Current { get; private set; }

        public void SetLevel(DifficultyLevel level)
        {
            level = Sanitize((int)level);
            if (Current.Level == level)
            {
                return;
            }

            Current = DifficultyProfile.For(level);
            _eventBus?.Publish(new DifficultyChanged(level));
        }

        public void Dispose() => _settingSubscription?.Dispose();

        private void OnSettingChanged(SettingChanged change)
        {
            if (change.Key == _settingKey)
            {
                SetLevel((DifficultyLevel)_settings.GetInt(_settingKey, (int)DifficultyLevel.Standard));
            }
        }

        private static DifficultyLevel Sanitize(int value) =>
            value < 0 || value > 2 ? DifficultyLevel.Standard : (DifficultyLevel)value;
    }
}
