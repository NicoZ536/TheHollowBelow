using System;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;

namespace HollowBelow.Gameplay.Player
{
    /// <summary>→ Contracts.Coupling.CouplingChanged (published at most 10 Hz, on ≥ 0.01 change or dampening toggle).</summary>
    public readonly struct CouplingUpdated
    {
        public CouplingUpdated(float coupling01, bool isDampened)
        {
            Coupling01 = coupling01;
            IsDampened = isDampened;
        }

        public float Coupling01 { get; }

        public bool IsDampened { get; }
    }

    [Serializable]
    public sealed class CouplingConfig
    {
        /// <summary>Gain per minute at full hum presence without the Quiet Cap (calibrated with story-audio's reference model).</summary>
        public float GainPerMinute = 0.025f;

        /// <summary>The Quiet Cap reduces the gain to this fraction.</summary>
        public float DampenedGainFactor = 0.15f;

        /// <summary>Decay per minute inside a Quiet Room.</summary>
        public float QuietRoomDecayPerMinute = 0.08f;

        public float PublishThreshold = 0.01f;
        public float MinPublishInterval = 0.1f;
    }

    /// <summary>
    /// Authoritative coupling of the player to the Choir (ADR-021, STORY_BIBLE §3.4). Rises with exposure to the
    /// facility's Hum, decays inside shielded Quiet Rooms, is dampened by the Quiet Cap and never falls below the story
    /// floor. Saved with the player ("player.coupling").
    /// </summary>
    public sealed class CouplingModel : ISaveable
    {
        public const string SaveSectionKey = "player.coupling";

        private readonly CouplingConfig _config;
        private readonly IEventBus _eventBus;
        private float _sincePublish = 999f;
        private float _publishedValue = -1f;
        private bool _publishedDampened;

        public CouplingModel(CouplingConfig config, IEventBus eventBus)
        {
            _config = config ?? new CouplingConfig();
            _eventBus = eventBus;
        }

        public float Coupling01 { get; private set; }

        public float StoryFloor01 { get; private set; }

        /// <summary>The Quiet Cap is worn.</summary>
        public bool IsDampened { get; private set; }

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public void SetStoryFloor(float floor01)
        {
            StoryFloor01 = MathX.Clamp01(floor01);
            if (Coupling01 < StoryFloor01)
            {
                Coupling01 = StoryFloor01;
            }

            Publish(force: false);
        }

        public void SetDampened(bool dampened)
        {
            if (IsDampened == dampened)
            {
                return;
            }

            IsDampened = dampened;
            Publish(force: true);
        }

        /// <param name="humPresence01">Hum presence at the player (IHumField, already includes global intensity; 0 in Quiet Rooms).</param>
        public void Tick(float deltaTime, float humPresence01, bool inQuietRoom)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float minutes = deltaTime / 60f;
            if (inQuietRoom)
            {
                Coupling01 -= _config.QuietRoomDecayPerMinute * minutes;
            }
            else
            {
                float gain = _config.GainPerMinute * MathX.Clamp01(humPresence01) * (IsDampened ? _config.DampenedGainFactor : 1f);
                Coupling01 += gain * minutes;
            }

            Coupling01 = MathX.Clamp(Coupling01, StoryFloor01, 1f);
            _sincePublish += deltaTime;
            Publish(force: false);
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteFloat("value", Coupling01);
            writer.WriteFloat("floor", StoryFloor01);
            writer.WriteBool("cap", IsDampened);
        }

        public void Restore(ISaveReader reader)
        {
            StoryFloor01 = MathX.Clamp01(reader.GetFloat("floor", 0f));
            Coupling01 = MathX.Clamp(reader.GetFloat("value", 0f), StoryFloor01, 1f);
            IsDampened = reader.GetBool("cap", false);
            Publish(force: true);
        }

        private void Publish(bool force)
        {
            if (_eventBus == null)
            {
                return;
            }

            bool changed = MathX.Abs(Coupling01 - _publishedValue) >= _config.PublishThreshold || IsDampened != _publishedDampened;
            if (!force && (!changed || _sincePublish < _config.MinPublishInterval))
            {
                return;
            }

            _sincePublish = 0f;
            _publishedValue = Coupling01;
            _publishedDampened = IsDampened;
            _eventBus.Publish(new CouplingUpdated(Coupling01, IsDampened));
        }
    }
}
