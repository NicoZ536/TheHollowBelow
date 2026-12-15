// QA fault-case tests for story events (Owner: qa-integration). Black-box against HollowBelow.Story.Domain.
// Project brief: "Was passiert, wenn ein Levelwechsel während eines Events stattfindet?" In the engine-free
// layer a level change interrupts the running sequence (DialogueRunner.Stop) and may be followed by save/load.
using System;
using System.Linq;
using HollowBelow.Core.Save;
using HollowBelow.Story.Domain;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class StoryEventFaultTests
    {
        private const string Script = @"
=== seq.qa_event
@context c
@channel world
SET counter.qa_step += 1
A sub.qa_001: First line.
SET flag.qa_midpoint = true
CHOICE
* choice.qa_a ""Stay"" -> seq.qa_stay
* choice.qa_b ""Run"" -> seq.qa_run
END

=== seq.qa_stay
@context c
@channel world
SET flag.qa_stayed = true
A sub.qa_002: Stayed.

=== seq.qa_run
@context c
@channel world
SET flag.qa_ran = true
A sub.qa_003: Ran.
";

        private static (DialogueRunner runner, StoryState state) Build()
        {
            var lib = new ScriptLibrary();
            lib.AddText(Script, "qa.hollow");
            lib.Validate(null);
            var errors = lib.Diagnostics.Where(d => d.IsError && !d.Message.Contains("German")).ToList();
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            var state = new StoryState();
            return (new DialogueRunner(lib, state), state);
        }

        [Test]
        public void LevelChangeWhileChoiceIsPending_StopsCleanlyWithoutApplyingLaterEffects()
        {
            var (runner, state) = Build();
            runner.Start("seq.qa_event");
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.Line));
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.Choice));
            Assert.That(runner.IsAwaitingChoice, Is.True);

            runner.Stop(); // zone unload / level change interrupts the event

            Assert.That(runner.IsRunning, Is.False);
            Assert.That(runner.IsAwaitingChoice, Is.False);
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.End), "an interrupted event must not continue by itself");
            Assert.That(state.GetCounter("counter.qa_step"), Is.EqualTo(1), "effects before the interruption stay applied");
            Assert.That(state.GetFlag("flag.qa_midpoint"), Is.True);
            Assert.That(state.GetFlag("flag.qa_stayed") || state.GetFlag("flag.qa_ran"), Is.False,
                "no branch may be applied without a player choice");
        }

        [Test]
        public void ChoosingAfterInterruption_IsRejectedOrIgnoredButNeverAppliesABranch()
        {
            var (runner, state) = Build();
            runner.Start("seq.qa_event");
            runner.Next();
            runner.Next();
            runner.Stop();
            try { runner.Choose("choice.qa_a"); }
            catch (InvalidOperationException) { /* acceptable: explicit rejection */ }
            Assert.That(state.GetFlag("flag.qa_stayed"), Is.False);
        }

        [Test]
        public void RestartAfterLevelChange_ReappliesIncrementsOnlyOncePerRun()
        {
            var (runner, state) = Build();
            runner.Start("seq.qa_event");
            runner.Next();
            runner.Stop();
            runner.Start("seq.qa_event"); // player re-enters the trigger after returning to the zone
            runner.Next();
            Assert.That(state.GetCounter("counter.qa_step"), Is.EqualTo(2),
                "each started run applies its SET once; once-only events must be guarded by a flag in content or trigger");
        }

        [Test]
        public void StoryStateSurvivesSaveDuringAnEvent()
        {
            var (runner, state) = Build();
            runner.Start("seq.qa_event");
            runner.Next();
            runner.Next();
            var storage = new MemorySaveStorage();
            var save = new SaveService(storage, null, "qa");
            save.Register(state);
            Assert.That(save.Save("slot_story", default).Success, Is.True);
            save.Unregister(state);

            var restored = new StoryState();
            var save2 = new SaveService(storage, null, "qa");
            save2.Register(restored);
            Assert.That(save2.Load("slot_story").Success, Is.True);
            Assert.That(restored.GetCounter("counter.qa_step"), Is.EqualTo(1));
            Assert.That(restored.GetFlag("flag.qa_midpoint"), Is.True);
        }

        [Test]
        public void UnknownSequence_FailsLoudlyOrEndsButDoesNotHang()
        {
            var (runner, _) = Build();
            try
            {
                runner.Start("seq.does_not_exist");
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.Collections.Generic.KeyNotFoundException)
            {
                Assert.Pass("rejected with " + ex.GetType().Name);
            }
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.End));
        }
    }
}
