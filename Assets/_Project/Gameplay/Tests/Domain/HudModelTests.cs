using HollowBelow.Gameplay.Hud;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class HudModelTests
    {
        private static HudInputs Calm => new HudInputs { Health01 = 1f, Stamina01 = 1f, PlayerControllable = true };

        [Test]
        public void PromptFadesInAndOutAndShowsHoldProgress()
        {
            var hud = new HudModel();
            HudInputs input = Calm;
            input.HasFocus = true;
            input.Prompt = new PromptInfo(InteractKind.Use, "ui.interact.force_open", 1.6f);
            input.Hold01 = 0.4f;
            hud.Tick(input, 0.05f);
            Assert.That(hud.Prompt.Alpha, Is.GreaterThan(0f).And.LessThan(1f));
            hud.Tick(input, 0.2f);
            Assert.That(hud.Prompt.Alpha, Is.EqualTo(1f));
            Assert.That(hud.Prompt.IsHold, Is.True);
            Assert.That(hud.Prompt.Hold01, Is.EqualTo(0.4f));
            Assert.That(hud.Prompt.LabelKey, Is.EqualTo("ui.interact.force_open"));

            input.HasFocus = false;
            hud.Tick(input, 0.3f);
            Assert.That(hud.Prompt.Visible, Is.False);
        }

        [Test]
        public void BlockedPromptsShowTheReasonAndNoHold()
        {
            var hud = new HudModel();
            HudInputs input = Calm;
            input.HasFocus = true;
            input.Prompt = new PromptInfo(InteractKind.Open, "ui.interact.open_door", 1f, true, "ui.interact.blocked.locked");
            hud.Tick(input, 0.5f);
            Assert.That(hud.Prompt.IsBlocked, Is.True);
            Assert.That(hud.Prompt.IsHold, Is.False);
            Assert.That(hud.Prompt.BlockedReasonKey, Is.EqualTo("ui.interact.blocked.locked"));
        }

        [Test]
        public void WatchShowsOnPressHidesOnSecondPressAndAutoShowsOnNewInjury()
        {
            var hud = new HudModel();
            HudInputs input = Calm;
            input.WatchPressed = true;
            hud.Tick(input, 0.016f);
            input.WatchPressed = false;
            hud.Tick(input, 0.5f);
            Assert.That(hud.Watch.Visible, Is.True);
            input.WatchPressed = true;
            hud.Tick(input, 0.016f);
            input.WatchPressed = false;
            hud.Tick(input, 0.5f);
            Assert.That(hud.Watch.Visible, Is.False);

            input.Injuries = InjuryKinds.Bleeding;
            input.Health01 = 0.6f;
            hud.Tick(input, 0.5f);
            Assert.That(hud.Watch.Visible, Is.True);
            Assert.That(hud.Watch.ConditionKey, Is.EqualTo(HudModel.ConditionInjured));
            Assert.That(hud.Watch.Injuries, Is.EqualTo(InjuryKinds.Bleeding));
        }

        [Test]
        public void HeartRateFollowsStressAndHealthSmoothly()
        {
            Assert.That(HudModel.TargetHeartRate(1f, 0f, 1f), Is.EqualTo(62f));
            Assert.That(HudModel.TargetHeartRate(0.2f, 1f, 0f), Is.GreaterThan(150f));
            var hud = new HudModel();
            HudInputs input = Calm;
            input.Stress01 = 1f;
            hud.Tick(input, 0.1f);
            Assert.That(hud.Watch.HeartRateBpm, Is.LessThan(80), "no jumps");
            for (int i = 0; i < 100; i++)
            {
                hud.Tick(input, 0.1f);
            }

            Assert.That(hud.Watch.HeartRateBpm, Is.EqualTo(132).Within(2));
            Assert.That(HudModel.ConditionFor(0.2f, InjuryKinds.None), Is.EqualTo(HudModel.ConditionCritical));
        }

        [Test]
        public void ToastsMergeExpireAndAreLimited()
        {
            var hud = new HudModel();
            hud.ShowToast(HudModel.ToastItemAdded, "item.battery", false);
            hud.ShowToast(HudModel.ToastItemAdded, "item.battery", false);
            Assert.That(hud.Toasts.Count, Is.EqualTo(1));
            Assert.That(hud.Toasts[0].Count, Is.EqualTo(2));
            hud.ShowToast(HudModel.ToastItemAdded, "item.fuse", false);
            hud.ShowToast(HudModel.ToastItemAdded, "item.medkit", false);
            hud.ShowToast("ui.interact.blocked.inventory_full", string.Empty, true);
            Assert.That(hud.Toasts.Count, Is.EqualTo(HudModel.MaxToasts));
            hud.Tick(Calm, 3f);
            Assert.That(hud.Toasts.Count, Is.Zero);
        }

        [Test]
        public void NothingShowsWhileThePlayerIsNotControllable()
        {
            var hud = new HudModel();
            HudInputs input = Calm;
            input.HasFocus = true;
            input.WatchPressed = true;
            input.PlayerControllable = false;
            hud.Tick(input, 1f);
            Assert.That(hud.Prompt.Visible, Is.False);
            Assert.That(hud.Watch.Visible, Is.False);
            hud.NotifySaved();
            Assert.That(hud.SaveIndicatorAlpha, Is.EqualTo(1f));
        }
    }
}
