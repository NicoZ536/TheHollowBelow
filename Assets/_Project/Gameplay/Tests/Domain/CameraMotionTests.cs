using HollowBelow.Gameplay.Player;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class CameraMotionTests
    {
        private const float Dt = 1f / 60f;

        private static float MaxBob(CameraComfort comfort, MovementInput input)
        {
            var movement = new PlayerMovementModel(new MovementConfig());
            var bob = new HeadBobModel(new HeadBobConfig());
            float max = 0f;
            for (int i = 0; i < 240; i++)
            {
                movement.Tick(input, MovementEnvironment.GroundedDefault(movement.LocalVelocity.magnitude), Dt, out _, out _);
                CameraOffset o = bob.Evaluate(movement, movement.LocalVelocity.magnitude, true, comfort, Dt);
                max = Mathf.Max(max, Mathf.Abs(o.Position.y));
            }

            return max;
        }

        [Test]
        public void HeadBobIsSubtleAndScalesWithGait()
        {
            float walk = MaxBob(CameraComfort.Default, new MovementInput { Move = Vector2.up });
            float sprint = MaxBob(CameraComfort.Default, new MovementInput { Move = Vector2.up, SprintHeld = true });
            Assert.That(walk, Is.GreaterThan(0.005f).And.LessThan(0.04f));
            Assert.That(sprint, Is.GreaterThan(walk).And.LessThan(0.07f));
        }

        [Test]
        public void HeadBobCanBeDisabledOrReduced()
        {
            var input = new MovementInput { Move = Vector2.up };
            float full = MaxBob(CameraComfort.Default, input);
            float reduced = MaxBob(new CameraComfort { HeadBobEnabled = true, ReduceMotion = true, ShakeScale = 1f }, input);
            float off = MaxBob(new CameraComfort { HeadBobEnabled = false, ShakeScale = 1f }, input);
            Assert.That(reduced, Is.LessThan(full * 0.5f));
            Assert.That(off, Is.LessThan(0.0005f));
        }

        [Test]
        public void CameraImpulsesDecayAndAreClamped()
        {
            var impulses = new CameraImpulseModel();
            for (int i = 0; i < 6; i++)
            {
                impulses.Add(1f, 1f);
            }

            Assert.That(impulses.ActiveCount, Is.EqualTo(4));
            float max = 0f;
            for (int i = 0; i < 30; i++)
            {
                CameraOffset o = impulses.Evaluate(CameraComfort.Default, Dt);
                max = Mathf.Max(max, Mathf.Abs(o.EulerDegrees.x), Mathf.Abs(o.EulerDegrees.z));
            }

            Assert.That(max, Is.LessThanOrEqualTo(impulses.MaxAngleDegrees));
            for (int i = 0; i < 120; i++)
            {
                impulses.Evaluate(CameraComfort.Default, Dt);
            }

            Assert.That(impulses.ActiveCount, Is.Zero);
        }

        [Test]
        public void ShakeScaleZeroDisablesShake()
        {
            var impulses = new CameraImpulseModel();
            impulses.Add(1f, 1f);
            CameraOffset o = impulses.Evaluate(new CameraComfort { HeadBobEnabled = true, ShakeScale = 0f }, Dt * 10f);
            Assert.That(o.EulerDegrees.sqrMagnitude, Is.Zero);
        }

        [Test]
        public void LookClampsPitchInvertsAndRespectsYawConstraint()
        {
            var look = new LookModel();
            look.Apply(new Vector2(0f, -500f));
            Assert.That(look.Pitch, Is.EqualTo(look.MaxPitch));
            look.InvertY = true;
            look.Apply(new Vector2(0f, -10f));
            Assert.That(look.Pitch, Is.EqualTo(look.MaxPitch - 10f).Within(1e-3f));

            look.SetRotation(90f, 0f);
            look.ConstrainYaw(90f, 30f);
            look.Apply(new Vector2(100f, 0f));
            Assert.That(look.Yaw, Is.EqualTo(120f).Within(1e-3f));
            look.Apply(new Vector2(-200f, 0f));
            Assert.That(look.Yaw, Is.EqualTo(60f).Within(1e-3f));
        }
    }
}
