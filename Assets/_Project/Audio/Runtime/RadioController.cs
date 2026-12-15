using System;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Story;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Ada's radio (ADR-024, S-10). EquipmentUsed for "item.radio": Toggle = on/off, Secondary = channel 1/2, Primary =
    /// push-to-talk click. The radio switches on when the story hands it over (flag.has_radio). Story radio conversations play
    /// regardless of the switch (never miss story). The Hunter's shoulder radio interferes in range (NearestEnemyChanged):
    /// static bursts on channel 1, his clear transmissions (bark pool hunter_search) on channel 2.
    /// </summary>
    public sealed class RadioController : IInitializable, ITickable, IDisposable
    {
        public const string ItemId = "item.radio";
        public const string HasRadioFlag = "flag.has_radio";

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly RadioModel _radio = new RadioModel();
        private readonly IRandomSource _random = new SystemRandomSource();
        private PoissonScheduler _bursts;
        private IDisposable _tick, _equipmentSub, _enemySub, _flagSub;
        private float _burstTimer = float.PositiveInfinity;

        public RadioController(IServiceRegistry services, IEventBus events, AudioCueService cues)
        {
            _services = services;
            _events = events;
            _cues = cues;
        }

        public RadioModel Radio => _radio;

        public void Initialize()
        {
            _bursts = new PoissonScheduler(_random, 6f, 1f, 20f);
            _equipmentSub = _events.Subscribe<EquipmentUsed>(OnEquipmentUsed);
            _enemySub = _events.Subscribe<NearestEnemyChanged>(OnNearestEnemy);
            _flagSub = _events.Subscribe<StoryFlagChanged>(OnFlagChanged);
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 145, 0.1f);
        }

        public void Tick(float deltaTime)
        {
            if (_radio.Interference <= 0f) return;
            _burstTimer -= deltaTime;
            if (_burstTimer > 0f) return;
            // NextInterval(rate) uses mean = 6 s / rate, so this yields the model's burst interval on average.
            _burstTimer = _bursts.NextInterval(6f / UnityEngine.Mathf.Max(0.5f, _radio.BurstInterval));
            if (_radio.HunterTransmissionsClear)
            {
                _events.Publish(new CreatureBarkRequested("hunter_search", null));
            }
            else
            {
                _cues.Play(AudioCueRequest.UI("sfx.radio.interference_hunter", _radio.Interference));
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _equipmentSub?.Dispose();
            _enemySub?.Dispose();
            _flagSub?.Dispose();
        }

        private void OnFlagChanged(StoryFlagChanged evt)
        {
            if (evt.FlagId == HasRadioFlag && evt.Value && !_radio.IsOn)
            {
                _radio.SetOn(true);
                Publish();
            }
        }

        private void OnEquipmentUsed(EquipmentUsed evt)
        {
            if (evt.ItemId != ItemId || evt.Phase != EquipmentInputPhase.Performed) return;
            switch (evt.Action)
            {
                case EquipmentAction.Toggle:
                    _radio.Toggle();
                    _cues.Play(AudioCueRequest.UI("sfx.radio.power"));
                    break;
                case EquipmentAction.Secondary:
                    _radio.NextChannel();
                    _cues.Play(AudioCueRequest.UI("sfx.radio.channel_switch"));
                    break;
                case EquipmentAction.Primary:
                    if (_radio.IsOn) _cues.Play(AudioCueRequest.UI("sfx.player.radio_mic_click"));
                    break;
            }
            Publish();
        }

        private void OnNearestEnemy(NearestEnemyChanged evt)
        {
            float before = _radio.Interference;
            _radio.UpdateNearestEnemy(evt.HasEnemy, evt.EnemyId, evt.DistanceMeters);
            if (before <= 0f && _radio.Interference > 0f) _burstTimer = 0.5f;
            if (_radio.Interference <= 0f) _burstTimer = float.PositiveInfinity;
            Publish();
        }

        private void Publish() => _events.Publish(new RadioStateChanged(_radio.IsOn, _radio.Channel, _radio.Interference));
    }
}
