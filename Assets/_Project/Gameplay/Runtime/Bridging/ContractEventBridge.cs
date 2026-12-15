using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Puzzles;
using ContractPuzzleSolved = HollowBelow.Contracts.Puzzles.PuzzleSolved;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Republishes gameplay-ai domain events as their contract counterparts (other sessions only see Contracts types).
    /// One subscription per event type for the whole game; allocation-free per event.
    /// </summary>
    public sealed class ContractEventBridge : IDisposable
    {
        private readonly IEventBus _bus;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();

        public ContractEventBridge(IEventBus bus)
        {
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _subscriptions.Add(bus.Subscribe<NoiseEmitted>(OnNoise));
            _subscriptions.Add(bus.Subscribe<StressRaised>(OnStress));
            _subscriptions.Add(bus.Subscribe<ItemsChanged>(OnItems));
            _subscriptions.Add(bus.Subscribe<VitalsUpdated>(OnVitals));
            _subscriptions.Add(bus.Subscribe<PlayerKilled>(OnKilled));
            _subscriptions.Add(bus.Subscribe<CameraShakeRequested>(OnShake));
            _subscriptions.Add(bus.Subscribe<HearingDamaged>(OnHearing));
            _subscriptions.Add(bus.Subscribe<InteractionDone>(OnInteraction));
            _subscriptions.Add(bus.Subscribe<StoryTriggerRaised>(OnStoryTrigger));
            _subscriptions.Add(bus.Subscribe<ThreatTierChanged>(OnThreat));
            _subscriptions.Add(bus.Subscribe<PuzzleCompleted>(OnPuzzle));
            _subscriptions.Add(bus.Subscribe<CouplingUpdated>(OnCoupling));
        }

        public void Dispose()
        {
            foreach (IDisposable s in _subscriptions)
            {
                s.Dispose();
            }

            _subscriptions.Clear();
        }

        private void OnNoise(NoiseEmitted e) => _bus.Publish(e.Noise.ToContract());

        private void OnStress(StressRaised e) => _bus.Publish(new StressImpulse(e.Amount01, e.ReasonId));

        private void OnItems(ItemsChanged e) => _bus.Publish(new InventoryChanged(e.ItemId, e.Kind.ToContract(), e.Delta, e.NewCount));

        private void OnVitals(VitalsUpdated e) => _bus.Publish(new PlayerVitalsChanged(e.Health01, e.Stress01, e.Injuries.ToContract()));

        private void OnKilled(PlayerKilled e) => _bus.Publish(new PlayerDied(e.Cause.ToContract(), e.SourceId));

        private void OnShake(CameraShakeRequested e) => _bus.Publish(new CameraImpulseRequested(e.Intensity01, e.DurationSeconds));

        private void OnHearing(HearingDamaged e) => _bus.Publish(new HearingImpairmentRequested(e.Intensity01, e.DurationSeconds));

        private void OnInteraction(InteractionDone e) => _bus.Publish(new InteractionPerformed(e.TargetId, (InteractionKind)(int)e.Kind, e.Outcome.ToContract()));

        private void OnStoryTrigger(StoryTriggerRaised e) => _bus.Publish(new StoryTriggerActivated(e.TriggerId));

        private void OnPuzzle(PuzzleCompleted e) => _bus.Publish(new ContractPuzzleSolved(e.PuzzleId));

        private void OnCoupling(CouplingUpdated e) => _bus.Publish(new CouplingChanged(e.Coupling01, e.IsDampened));

        private void OnThreat(ThreatTierChanged e) => _bus.Publish(new ThreatLevelChanged(e.Previous.ToContract(), e.Current.ToContract()));
    }
}
