using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Interaction;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class InteractionTests
    {
        private sealed class FakeInteractable : IInteractionTarget
        {
            public float Hold;
            public bool Blocked;
            public int Calls;
            public string TargetId { get; set; } = "test.thing";

            public bool TryGetPrompt(out PromptInfo prompt)
            {
                prompt = new PromptInfo(InteractKind.Use, "ui.test", Hold, Blocked, Blocked ? "ui.blocked" : null);
                return true;
            }

            public InteractOutcome Interact()
            {
                Calls++;
                return Blocked ? InteractOutcome.Blocked : InteractOutcome.Success;
            }
        }


        [Test]
        public void SelectorPrefersCrosshairAndKeepsFocus()
        {
            var a = new FakeInteractable();
            var b = new FakeInteractable();
            var selector = new InteractionSelector();
            var eye = new Vec3(0f, 1.6f, 0f);
            var list = new List<InteractionCandidate>
            {
                new InteractionCandidate(a, eye + new Vec3(0.25f, 0f, 1.5f), true),
                new InteractionCandidate(b, eye + new Vec3(0f, 0f, 1.6f), true)
            };
            Assert.That(selector.Select(list, eye, Vec3.forward, null), Is.SameAs(b));

            // Nearly equal: the current focus stays.
            var list2 = new List<InteractionCandidate>
            {
                new InteractionCandidate(a, eye + new Vec3(0.05f, 0f, 1.5f), true),
                new InteractionCandidate(b, eye + new Vec3(0f, 0f, 1.5f), true)
            };
            Assert.That(selector.Select(list2, eye, Vec3.forward, a), Is.SameAs(a));
        }

        [Test]
        public void SelectorIgnoresFarBehindAndOccluded()
        {
            var a = new FakeInteractable();
            var selector = new InteractionSelector();
            Vec3 eye = Vec3.zero;
            Assert.That(selector.Select(new[] { new InteractionCandidate(a, new Vec3(0, 0, 5f), true) }, eye, Vec3.forward, null), Is.Null);
            Assert.That(selector.Select(new[] { new InteractionCandidate(a, new Vec3(0, 0, -1f), true) }, eye, Vec3.forward, null), Is.Null);
            Assert.That(selector.Select(new[] { new InteractionCandidate(a, new Vec3(0, 0, 1f), false) }, eye, Vec3.forward, null), Is.Null);
        }

        [Test]
        public void PressInteractionPublishesContractEvents()
        {
            var bus = new EventBus();
            using var performed = new EventRecorder<InteractionDone>(bus);
            using var focus = new EventRecorder<InteractionFocusChanged>(bus);
            var controller = new InteractionController(bus, new PlayerInputLock(bus));
            var target = new FakeInteractable();
            controller.Tick(target, false, false, 0.016f);
            Assert.That(controller.HasFocus, Is.True);
            Assert.That(focus.Events.Count, Is.EqualTo(1));
            controller.Tick(target, true, true, 0.016f);
            Assert.That(target.Calls, Is.EqualTo(1));
            Assert.That(performed.Last.Outcome, Is.EqualTo(InteractOutcome.Success));
            Assert.That(performed.Last.TargetId, Is.EqualTo("test.thing"));
        }

        [Test]
        public void HoldInteractionCompletesAfterDurationAndOnlyOnce()
        {
            var controller = new InteractionController(null, null);
            var target = new FakeInteractable { Hold = 1f };
            controller.Tick(target, true, true, 0.1f);
            for (int i = 0; i < 8; i++)
            {
                controller.Tick(target, false, true, 0.1f);
            }

            Assert.That(target.Calls, Is.Zero);
            Assert.That(controller.HoldProgress01, Is.GreaterThan(0.8f));
            for (int i = 0; i < 20; i++)
            {
                controller.Tick(target, false, true, 0.1f);
            }

            Assert.That(target.Calls, Is.EqualTo(1), "holding longer does not repeat");
            controller.Tick(target, false, false, 0.1f);
            Assert.That(controller.HoldProgress01, Is.Zero);
        }

        [Test]
        public void ReleasingEarlyCancelsHoldAndHoldToPressAccessibilityWorks()
        {
            var controller = new InteractionController(null, null);
            var target = new FakeInteractable { Hold = 1f };
            controller.Tick(target, true, true, 0.5f);
            controller.Tick(target, false, false, 0.1f);
            controller.Tick(target, true, true, 0.5f);
            Assert.That(target.Calls, Is.Zero);

            controller.HoldToPress = true;
            controller.Tick(target, true, true, 0.3f);
            Assert.That(target.Calls, Is.EqualTo(1));
        }

        [Test]
        public void InputLockHidesFocusAndBlocksInteraction()
        {
            var inputLock = new PlayerInputLock(null);
            var controller = new InteractionController(null, inputLock);
            var target = new FakeInteractable();
            using (inputLock.Acquire("reading"))
            {
                controller.Tick(target, true, true, 0.016f);
                Assert.That(controller.HasFocus, Is.False);
                Assert.That(target.Calls, Is.Zero);
            }

            controller.Tick(target, true, true, 0.016f);
            Assert.That(target.Calls, Is.EqualTo(1));
        }

        [Test]
        public void BlockedPromptStillGivesFeedbackOnPress()
        {
            var controller = new InteractionController(null, null);
            var target = new FakeInteractable { Blocked = true, Hold = 2f };
            controller.Tick(target, true, true, 0.016f);
            Assert.That(target.Calls, Is.EqualTo(1), "blocked prompts never require holding");
            Assert.That(controller.LastResult, Is.EqualTo(InteractOutcome.Blocked));
        }

        [Test]
        public void InputLockIsReferenceCountedAndIdempotent()
        {
            var bus = new EventBus();
            using var changes = new EventRecorder<PlayerInputLockChanged>(bus);
            var inputLock = new PlayerInputLock(bus);
            var a = inputLock.Acquire("menu");
            var b = inputLock.Acquire("cutscene");
            a.Dispose();
            a.Dispose();
            Assert.That(inputLock.IsLocked, Is.True);
            b.Dispose();
            Assert.That(inputLock.IsLocked, Is.False);
            Assert.That(changes.Events.Count, Is.EqualTo(2));
        }
    }
}
