using System;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Player;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

namespace HollowBelow.Gameplay.Player.Vitals
{
    /// <summary>Medical treatments offered by consumable items.</summary>
    public enum TreatmentKind
    {
        /// <summary>Stops bleeding, small heal.</summary>
        Bandage = 0,

        /// <summary>Large heal, stops bleeding.</summary>
        Medkit = 1,

        /// <summary>Suppresses fracture limp and lowers stress for a while.</summary>
        Painkillers = 2,

        /// <summary>Stabilizes a fracture permanently (reduced limp until the end of the chapter).</summary>
        Splint = 3,

        /// <summary>Calms the player (sedative/inhaler): lowers stress strongly.</summary>
        Sedative = 4
    }

    [Serializable]
    public sealed class VitalsConfig
    {
        public float MaxHealth = 100f;
        public float BleedDamagePerSecond = 0.9f;
        public float MinorBleedSelfStopSeconds = 25f;
        public float MinorBleedSeverity = 0.4f;
        public float ConcussionSeconds = 40f;
        public float BurnSeconds = 60f;
        public float PainkillerSeconds = 150f;
        public float FallDamageSpeedThreshold = 7.5f;
        public float FallDamagePerSpeed = 13f;
        public float StressDecayPerSecond = 0.025f;
        public float StressPerDamagePoint = 0.008f;
        public float BandageHeal = 10f;
        public float MedkitHeal = 55f;
        public float SedativeStressRelief = 0.5f;
        public float PainkillerStressRelief = 0.15f;
        public float PublishInterval = 0.1f;
    }

    /// <summary>
    /// Player health, injuries (bleeding, fracture, concussion, burn) and psychological stress.
    /// Pure C#: the engine forwards damage from hazards/enemies and ticks it once per frame.
    /// Implements <see cref="IDamageable"/> so enemies and world hazards damage the player through the contract.
    /// </summary>
    public sealed class PlayerVitals : IDamageable, ISaveable, IDisposable
    {
        public const string SaveSectionKey = "player.vitals";

        private readonly VitalsConfig _config;
        private readonly IEventBus _eventBus;
        private readonly IDifficultyService _difficulty;
        private readonly IDisposable _stressSubscription;

        private float _bleedSeverity;
        private float _bleedTimer;
        private float _concussionTimer;
        private float _burnTimer;
        private float _painkillerTimer;
        private bool _fracture;
        private bool _splinted;
        private float _sinceDamage = 999f;
        private float _publishTimer;
        private float _lastPublishedHealth = -1f;
        private float _lastPublishedStress = -1f;
        private InjuryFlags _lastPublishedInjuries;
        private bool _deathPublished;

        public PlayerVitals(VitalsConfig config, IEventBus eventBus, IDifficultyService difficulty)
        {
            _config = config ?? new VitalsConfig();
            _eventBus = eventBus;
            _difficulty = difficulty;
            Health = _config.MaxHealth;
            if (eventBus != null)
            {
                _stressSubscription = eventBus.Subscribe<StressImpulse>(e => AddStress(e.Amount01));
            }
        }

        public float Health { get; private set; }

        public float MaxHealth => _config.MaxHealth;

        public float Health01 => Health / _config.MaxHealth;

        public float Stress01 { get; private set; }

        public bool IsAlive => Health > 0f;

        /// <summary>Damage is ignored (scripted sequences, cutscenes).</summary>
        public bool IsInvulnerable { get; set; }

        public bool IsBleeding => _bleedSeverity > 0f;

        public bool HasFracture => _fracture;

        public bool IsPainSuppressed => _painkillerTimer > 0f;

        public InjuryFlags Injuries
        {
            get
            {
                InjuryFlags flags = InjuryFlags.None;
                if (_bleedSeverity > 0f)
                {
                    flags |= InjuryFlags.Bleeding;
                }

                if (_fracture)
                {
                    flags |= InjuryFlags.Fracture;
                }

                if (_concussionTimer > 0f)
                {
                    flags |= InjuryFlags.Concussion;
                }

                if (_burnTimer > 0f)
                {
                    flags |= InjuryFlags.Burn;
                }

                return flags;
            }
        }

        /// <summary>Movement restrictions caused by the current condition.</summary>
        public MovementImpairment Impairment
        {
            get
            {
                MovementImpairment result = MovementImpairment.None;
                if (Health01 < 0.25f)
                {
                    result.SpeedMultiplier *= 0.88f;
                    result.StaminaRegenMultiplier *= 0.8f;
                }

                if (_fracture)
                {
                    float limp = _splinted ? 0.45f : 1f;
                    if (_painkillerTimer > 0f)
                    {
                        limp *= 0.4f;
                    }

                    result.Limp01 = limp;
                    result.SpeedMultiplier *= Mathf.Lerp(1f, 0.68f, limp);
                    result.CanSprint = limp < 0.3f;
                    result.CanJump = false;
                }

                if (_concussionTimer > 0f)
                {
                    result.Sway01 = Mathf.Clamp01(_concussionTimer / _config.ConcussionSeconds);
                }

                if (_burnTimer > 0f)
                {
                    result.StaminaRegenMultiplier *= 0.75f;
                }

                if (Stress01 > 0.8f)
                {
                    result.StaminaRegenMultiplier *= 0.8f;
                }

                return result;
            }
        }

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || IsInvulnerable || info.Amount <= 0f)
            {
                return;
            }

            float multiplier = info.Type == DamageType.Scripted ? 1f : (_difficulty?.Current.DamageTakenMultiplier ?? 1f);
            float amount = info.Amount * multiplier;
            Health = Mathf.Max(0f, Health - amount);
            _sinceDamage = 0f;
            AddStress(amount * _config.StressPerDamagePoint);
            ApplyInjuries(info.Type, amount);

            _eventBus?.Publish(new CameraImpulseRequested(Mathf.Clamp01(amount / 40f), 0.25f + Mathf.Min(0.5f, amount / 100f)));
            PublishVitals(force: true);

            if (!IsAlive && !_deathPublished)
            {
                _deathPublished = true;
                _eventBus?.Publish(new PlayerDied(info.Type, info.SourceId));
            }
        }

        /// <summary>Called by the controller when landing. Returns the applied damage (0 below threshold).</summary>
        public float ApplyFallDamage(float landingSpeed, Vector3 position)
        {
            float excess = landingSpeed - _config.FallDamageSpeedThreshold;
            if (excess <= 0f)
            {
                return 0f;
            }

            float damage = excess * _config.FallDamagePerSpeed;
            ApplyDamage(new DamageInfo(damage, DamageType.Fall, position, Vector3.down, 0));
            return damage;
        }

        public void AddStress(float amount01)
        {
            if (float.IsNaN(amount01))
            {
                return;
            }

            Stress01 = Mathf.Clamp01(Stress01 + amount01);
        }

        /// <summary>Applies a treatment. Returns false if it would have no effect (the item is then not consumed).</summary>
        public bool ApplyTreatment(TreatmentKind kind)
        {
            if (!IsAlive)
            {
                return false;
            }

            bool hadEffect = false;
            switch (kind)
            {
                case TreatmentKind.Bandage:
                    hadEffect = _bleedSeverity > 0f || Health < _config.MaxHealth;
                    _bleedSeverity = 0f;
                    Heal(_config.BandageHeal);
                    break;
                case TreatmentKind.Medkit:
                    hadEffect = _bleedSeverity > 0f || Health < _config.MaxHealth;
                    _bleedSeverity = 0f;
                    Heal(_config.MedkitHeal);
                    break;
                case TreatmentKind.Painkillers:
                    hadEffect = _fracture || Stress01 > 0.05f || _concussionTimer > 0f;
                    if (hadEffect)
                    {
                        _painkillerTimer = _config.PainkillerSeconds;
                        AddStress(-_config.PainkillerStressRelief);
                    }

                    break;
                case TreatmentKind.Splint:
                    hadEffect = _fracture && !_splinted;
                    _splinted |= _fracture;
                    break;
                case TreatmentKind.Sedative:
                    hadEffect = Stress01 > 0.05f;
                    AddStress(-_config.SedativeStressRelief);
                    break;
            }

            if (hadEffect)
            {
                PublishVitals(force: true);
            }

            return hadEffect;
        }

        /// <summary>Heals up to max health (no effect when dead).</summary>
        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return;
            }

            Health = Mathf.Min(_config.MaxHealth, Health + amount);
        }

        /// <summary>Full reset (new game, respawn at checkpoint without save data).</summary>
        public void ResetToFull()
        {
            Health = _config.MaxHealth;
            Stress01 = 0f;
            _bleedSeverity = 0f;
            _concussionTimer = 0f;
            _burnTimer = 0f;
            _painkillerTimer = 0f;
            _fracture = false;
            _splinted = false;
            _deathPublished = false;
            _sinceDamage = 999f;
            PublishVitals(force: true);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || !IsAlive)
            {
                return;
            }

            _sinceDamage += deltaTime;
            DifficultyProfile difficulty = _difficulty?.Current;

            if (_bleedSeverity > 0f)
            {
                float bleedMult = difficulty?.BleedingMultiplier ?? 1f;
                Health = Mathf.Max(0f, Health - _config.BleedDamagePerSecond * _bleedSeverity * bleedMult * deltaTime);
                _bleedTimer += deltaTime;
                if (_bleedSeverity < _config.MinorBleedSeverity && _bleedTimer >= _config.MinorBleedSelfStopSeconds)
                {
                    _bleedSeverity = 0f;
                }

                if (!IsAlive && !_deathPublished)
                {
                    _deathPublished = true;
                    PublishVitals(force: true);
                    _eventBus?.Publish(new PlayerDied(DamageType.Laceration, 0));
                    return;
                }
            }
            else if (difficulty != null && _sinceDamage >= difficulty.HealthRegenDelaySeconds)
            {
                float cap = difficulty.HealthRegenCap01 * _config.MaxHealth;
                if (Health < cap)
                {
                    Health = Mathf.Min(cap, Health + difficulty.HealthRegenPerSecond * deltaTime);
                }
            }

            _concussionTimer = Mathf.Max(0f, _concussionTimer - deltaTime);
            _burnTimer = Mathf.Max(0f, _burnTimer - deltaTime);
            _painkillerTimer = Mathf.Max(0f, _painkillerTimer - deltaTime);

            // Stress relaxes towards a baseline that rises with injuries and low health.
            float baseline = Mathf.Clamp01((1f - Health01) * 0.35f + (_fracture ? 0.1f : 0f) + (_bleedSeverity > 0f ? 0.1f : 0f));
            if (Stress01 > baseline)
            {
                Stress01 = Mathf.Max(baseline, Stress01 - _config.StressDecayPerSecond * deltaTime);
            }
            else
            {
                Stress01 = Mathf.Min(baseline, Stress01 + _config.StressDecayPerSecond * 0.5f * deltaTime);
            }

            _publishTimer += deltaTime;
            if (_publishTimer >= _config.PublishInterval)
            {
                _publishTimer = 0f;
                PublishVitals(force: false);
            }
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteFloat("health", Health);
            writer.WriteFloat("stress", Stress01);
            writer.WriteFloat("bleed", _bleedSeverity);
            writer.WriteFloat("bleed_t", _bleedTimer);
            writer.WriteFloat("concussion", _concussionTimer);
            writer.WriteFloat("burn", _burnTimer);
            writer.WriteFloat("painkiller", _painkillerTimer);
            writer.WriteBool("fracture", _fracture);
            writer.WriteBool("splinted", _splinted);
        }

        public void Restore(ISaveReader reader)
        {
            if (reader.Version == 0)
            {
                ResetToFull();
                return;
            }

            // A saved game must never load a dead player.
            Health = Mathf.Clamp(reader.GetFloat("health", _config.MaxHealth), 1f, _config.MaxHealth);
            Stress01 = Mathf.Clamp01(reader.GetFloat("stress", 0f));
            _bleedSeverity = Mathf.Clamp01(reader.GetFloat("bleed", 0f));
            _bleedTimer = Mathf.Max(0f, reader.GetFloat("bleed_t", 0f));
            _concussionTimer = Mathf.Max(0f, reader.GetFloat("concussion", 0f));
            _burnTimer = Mathf.Max(0f, reader.GetFloat("burn", 0f));
            _painkillerTimer = Mathf.Max(0f, reader.GetFloat("painkiller", 0f));
            _fracture = reader.GetBool("fracture", false);
            _splinted = _fracture && reader.GetBool("splinted", false);
            _deathPublished = false;
            _sinceDamage = 999f;
            PublishVitals(force: true);
        }

        public void Dispose() => _stressSubscription?.Dispose();

        private void ApplyInjuries(DamageType type, float amount)
        {
            switch (type)
            {
                case DamageType.Laceration:
                case DamageType.Bite:
                    AddBleeding(amount / (type == DamageType.Bite ? 35f : 45f));
                    break;
                case DamageType.Fall:
                    if (amount >= 22f)
                    {
                        _fracture = true;
                        _splinted = false;
                    }

                    if (amount >= 35f)
                    {
                        Concuss(amount);
                    }

                    break;
                case DamageType.Crush:
                    if (amount >= 18f)
                    {
                        _fracture = true;
                        _splinted = false;
                    }

                    break;
                case DamageType.Blunt:
                    if (amount >= 18f)
                    {
                        Concuss(amount);
                    }

                    break;
                case DamageType.Burn:
                    _burnTimer = Mathf.Max(_burnTimer, _config.BurnSeconds);
                    break;
                case DamageType.Electric:
                    _burnTimer = Mathf.Max(_burnTimer, _config.BurnSeconds * 0.5f);
                    Concuss(amount * 0.6f);
                    break;
            }
        }

        private void AddBleeding(float severity)
        {
            if (severity <= 0.05f)
            {
                return;
            }

            _bleedSeverity = Mathf.Clamp01(Mathf.Max(_bleedSeverity, 0f) + severity);
            _bleedTimer = 0f;
        }

        private void Concuss(float amount)
        {
            float seconds = _config.ConcussionSeconds * Mathf.Clamp01(amount / 40f);
            _concussionTimer = Mathf.Max(_concussionTimer, seconds);
            _eventBus?.Publish(new HearingImpairmentRequested(Mathf.Clamp01(amount / 50f), Mathf.Min(8f, seconds * 0.25f)));
        }

        private void PublishVitals(bool force)
        {
            if (_eventBus == null)
            {
                return;
            }

            float health01 = Health01;
            InjuryFlags injuries = Injuries;
            if (!force && Mathf.Abs(health01 - _lastPublishedHealth) < 0.005f && Mathf.Abs(Stress01 - _lastPublishedStress) < 0.01f
                && injuries == _lastPublishedInjuries)
            {
                return;
            }

            _lastPublishedHealth = health01;
            _lastPublishedStress = Stress01;
            _lastPublishedInjuries = injuries;
            _eventBus.Publish(new PlayerVitalsChanged(health01, Stress01, injuries));
        }
    }
}
