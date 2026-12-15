using HollowBelow.Audio.Domain;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    public class CreatureVoiceRulesTests
    {
        [Test]
        public void ListenerHoldsBreathOnlyWhileListening()
        {
            Assert.That(CreatureVoiceRules.For(CreatureArchetype.Listener, CreatureState.Listen).HoldBreath, Is.True);
            Assert.That(CreatureVoiceRules.For(CreatureArchetype.Listener, CreatureState.Patrol).HoldBreath, Is.False);
            Assert.That(CreatureVoiceRules.HoldReleaseCue(CreatureArchetype.Listener), Is.EqualTo("sfx.enemy.listener.breath_hold_release"));
        }

        [Test]
        public void WatcherIsNearlySilentButDistortsTheRoom()
        {
            var stalk = CreatureVoiceRules.For(CreatureArchetype.Watcher, CreatureState.Stalk);
            Assert.That(stalk.Breathes, Is.False);
            Assert.That(stalk.LoopCue, Is.EqualTo("sfx.enemy.watcher.distortion_field"));
            Assert.That(stalk.BarkPool, Is.EqualTo("watcher"));
        }

        [Test]
        public void HunterEscalatesWithState()
        {
            var patrol = CreatureVoiceRules.For(CreatureArchetype.Hunter, CreatureState.Patrol);
            var chase = CreatureVoiceRules.For(CreatureArchetype.Hunter, CreatureState.Chase);
            Assert.That(chase.Exertion, Is.GreaterThan(patrol.Exertion));
            Assert.That(chase.BarkPool, Is.EqualTo("hunter_chase"));
            Assert.That(chase.BarkInterval, Is.LessThan(CreatureVoiceRules.For(CreatureArchetype.Hunter, CreatureState.Search).BarkInterval));
            Assert.That(patrol.LoopCue, Is.EqualTo("sfx.enemy.hunter.radio_static"), "shoulder radio is always audible");
        }

        [Test]
        public void DisabledCreaturesAreSilentAndUnknownIdsIgnored()
        {
            Assert.That(CreatureVoiceRules.For(CreatureArchetype.Hunter, CreatureState.Disabled).Breathes, Is.False);
            Assert.That(CreatureVoiceRules.ArchetypeFromId("enemy.unknown"), Is.EqualTo(CreatureArchetype.Unknown));
            Assert.That(CreatureVoiceRules.ArchetypeFromId("enemy.listener"), Is.EqualTo(CreatureArchetype.Listener));
        }
    }
}
