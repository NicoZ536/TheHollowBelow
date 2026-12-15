using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Save;
using HollowBelow.Flow.Domain;
using NUnit.Framework;

namespace HollowBelow.Flow.Tests
{
    internal sealed class FakeHost : ISessionFlowHost
    {
        public readonly List<string> Journal = new List<string>();
        public readonly HashSet<string> ActiveZones = new HashSet<string>();
        public bool ActivateImmediately = true;
        public bool PlacementSucceeds = true;
        public string LastFailure;

        public void ActivateZone(string zoneId)
        {
            Journal.Add("activate:" + zoneId);
            if (ActivateImmediately)
            {
                ActiveZones.Add(zoneId);
            }
        }

        public bool IsZoneActive(string zoneId) => ActiveZones.Contains(zoneId);

        public bool TryPlacePlayer(string spawnId)
        {
            Journal.Add("place:" + spawnId);
            return PlacementSucceeds;
        }

        public void DespawnPlayer() => Journal.Add("despawn");

        public void ReportFailure(string reason, string slotId)
        {
            LastFailure = reason;
            Journal.Add("fail:" + slotId);
        }
    }

    internal sealed class ZoneSaveable : ISaveable
    {
        public string SaveKey => "test.value";

        public int SaveVersion => 1;

        public int Value { get; set; }

        public void Capture(ISaveWriter writer) => writer.WriteInt("value", Value);

        public void Restore(ISaveReader reader) => Value = reader.GetInt("value", 0);
    }

    public class SessionFlowControllerTests
    {
        private FakeHost _host;
        private SaveService _saves;
        private GameStateMachine _state;
        private SessionFlowController _flow;
        private DateTime _now;

        [SetUp]
        public void Setup()
        {
            _host = new FakeHost();
            _now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
            _saves = new SaveService(new MemorySaveStorage(), new EventBus(), "test", () => _now);
            _state = new GameStateMachine(new EventBus(), GameState.MainMenu);
            var options = new SessionFlowOptions
            {
                FallbackSpawnForZone = zone => zone == "zone.z3_clinical" ? "spawn.z3_quiet_room_1" : "spawn.z0_studio_start"
            };
            _flow = new SessionFlowController(_host, _saves, _state, options);
        }

        [Test]
        public void NewGame_ActivatesStudio_PlacesPlayer_AndPlays()
        {
            Assert.That(_flow.StartNewGame(), Is.True);
            Assert.That(_state.Current, Is.EqualTo(GameState.Loading));
            Assert.That(_flow.IsBusy, Is.True);

            _flow.Tick(0.016f);

            Assert.That(_flow.Phase, Is.EqualTo(FlowPhase.Running));
            Assert.That(_state.Current, Is.EqualTo(GameState.Playing));
            Assert.That(_host.Journal, Is.EqualTo(new[] { "despawn", "activate:zone.z0_studio", "place:spawn.z0_studio_start" }));
        }

        [Test]
        public void NewGame_ResetsWorldState()
        {
            var participant = new ZoneSaveable { Value = 5 };
            _saves.Register(participant);

            _flow.StartNewGame();

            Assert.That(participant.Value, Is.EqualTo(0));
        }

        [Test]
        public void WaitsForZoneActivation()
        {
            _host.ActivateImmediately = false;
            _flow.StartNewGame();

            _flow.Tick(1f);
            Assert.That(_flow.Phase, Is.EqualTo(FlowPhase.ActivatingZone));

            _host.ActiveZones.Add("zone.z0_studio");
            _flow.Tick(0.1f);
            Assert.That(_flow.Phase, Is.EqualTo(FlowPhase.Running));
        }

        [Test]
        public void ZoneTimeout_FailsBackToMainMenu()
        {
            _host.ActivateImmediately = false;
            _flow.StartNewGame();

            _flow.Tick(61f);

            Assert.That(_flow.Phase, Is.EqualTo(FlowPhase.Idle));
            Assert.That(_state.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(_host.LastFailure, Does.Contain("timed out"));
        }

        [Test]
        public void LoadSlot_UsesSavedZone_AndFallbackSpawn()
        {
            _saves.Save("slot_1", new SaveMetadata("Clinical", "zone.z3_clinical", 100));

            Assert.That(_flow.LoadSlot("slot_1"), Is.True);
            _flow.Tick(0.016f);

            Assert.That(_flow.CurrentZoneId, Is.EqualTo("zone.z3_clinical"));
            Assert.That(_host.Journal, Does.Contain("place:spawn.z3_quiet_room_1"));
            Assert.That(_state.Current, Is.EqualTo(GameState.Playing));
        }

        [Test]
        public void LoadSlot_Missing_ReportsFailure()
        {
            Assert.That(_flow.LoadSlot("slot_3"), Is.False);
            Assert.That(_state.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(_host.Journal, Does.Contain("fail:slot_3"));
        }

        [Test]
        public void LoadSlot_InvalidId_IsRejectedWithoutSideEffects()
        {
            Assert.That(_flow.LoadSlot("../escape"), Is.False);
            Assert.That(_host.Journal, Is.Empty);
        }

        [Test]
        public void PlacementFailure_ReturnsToMenu()
        {
            _host.PlacementSucceeds = false;
            _flow.StartNewGame();
            _flow.Tick(0.016f);

            Assert.That(_state.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(_host.LastFailure, Does.Contain("could not be placed"));
        }

        [Test]
        public void Death_ShowsGameOver_ThenReloadsCheckpoint()
        {
            _saves.Save("checkpoint", new SaveMetadata("cp", "zone.z3_clinical", 10));
            _flow.StartNewGame();
            _flow.Tick(0.016f);

            _flow.OnPlayerDied();
            Assert.That(_state.Current, Is.EqualTo(GameState.GameOver));

            _flow.Tick(3.9f);
            Assert.That(_flow.Phase, Is.EqualTo(FlowPhase.GameOver));

            _flow.Tick(0.2f);
            _flow.Tick(0.016f);
            Assert.That(_flow.CurrentZoneId, Is.EqualTo("zone.z3_clinical"));
            Assert.That(_state.Current, Is.EqualTo(GameState.Playing));
        }

        [Test]
        public void Death_ReloadsNewestOfCheckpointAndAutosave()
        {
            _saves.Save("checkpoint", new SaveMetadata("cp", "zone.z2_level1", 10));
            _now = _now.AddMinutes(3);
            _saves.Save("autosave", new SaveMetadata("auto", "zone.z3_clinical", 20));
            _flow.StartNewGame();
            _flow.Tick(0.016f);

            _flow.OnPlayerDied();
            _flow.Tick(5f);
            _flow.Tick(0.016f);

            Assert.That(_flow.CurrentZoneId, Is.EqualTo("zone.z3_clinical"));
        }

        [Test]
        public void Death_WithoutAnySave_StartsNewGame()
        {
            _flow.StartNewGame();
            _flow.Tick(0.016f);
            _flow.OnPlayerDied();

            _flow.Tick(5f);
            _flow.Tick(0.016f);

            Assert.That(_flow.CurrentZoneId, Is.EqualTo("zone.z0_studio"));
            Assert.That(_state.Current, Is.EqualTo(GameState.Playing));
        }

        [Test]
        public void Death_IsIgnoredOutsideRunningSession()
        {
            _flow.OnPlayerDied();
            Assert.That(_state.Current, Is.EqualTo(GameState.MainMenu));
        }

        [Test]
        public void FlowNeverWritesSaves()
        {
            _flow.StartNewGame();
            _flow.Tick(0.016f);
            _flow.OnPlayerDied();
            _flow.Tick(5f);
            _flow.Tick(0.016f);

            Assert.That(_saves.GetSlotIds(), Is.Empty);
        }

        [Test]
        public void FindContinueSlot_PicksNewestReadableSlot()
        {
            Assert.That(_flow.FindContinueSlot(), Is.Null);
            _saves.Save("slot_2", new SaveMetadata("a", "zone.z2_level1", 1));
            _now = _now.AddMinutes(5);
            _saves.Save("autosave", new SaveMetadata("b", "zone.z3_clinical", 2));

            Assert.That(_flow.FindContinueSlot(), Is.EqualTo("autosave"));
        }

        [Test]
        public void ReturnToMainMenu_FromPlaying_GoesThroughPause()
        {
            _flow.StartNewGame();
            _flow.Tick(0.016f);

            _flow.ReturnToMainMenu();

            Assert.That(_state.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(_flow.Phase, Is.EqualTo(FlowPhase.Idle));
        }

        [Test]
        public void BusyFlow_RejectsSecondRequest()
        {
            _host.ActivateImmediately = false;
            Assert.That(_flow.StartNewGame(), Is.True);
            Assert.That(_flow.StartNewGame(), Is.False);
            Assert.That(_flow.LoadSlot("slot_1"), Is.False);
        }
    }
}
