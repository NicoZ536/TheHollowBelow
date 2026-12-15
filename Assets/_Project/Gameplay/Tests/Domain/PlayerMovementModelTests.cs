using HollowBelow.Gameplay.Player;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class PlayerMovementModelTests
    {
        private const float Dt = 1f / 60f;

        private static void Run(PlayerMovementModel model, MovementInput input, float seconds, System.Action<FootstepInfo> onStep = null, bool grounded = true, bool canStand = true)
        {
            int frames = MathX.RoundToInt(seconds / Dt);
            for (int i = 0; i < frames; i++)
            {
                var env = MovementEnvironment.GroundedDefault(model.LocalVelocity.magnitude);
                env.IsGrounded = grounded;
                env.CanStand = canStand;
                model.Tick(input, env, Dt, out FootstepInfo? step, out float _);
                if (step.HasValue)
                {
                    onStep?.Invoke(step.Value);
                }
            }
        }

        [Test]
        public void WalkingReachesWalkSpeedWithAcceleration()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            var input = new MovementInput { Move = new Vec2(0f, 1f) };
            Run(model, input, 0.05f);
            Assert.That(model.LocalVelocity.y, Is.LessThan(model.Config.WalkSpeed), "accelerates instead of snapping");
            Run(model, input, 1f);
            Assert.That(model.LocalVelocity.y, Is.EqualTo(model.Config.WalkSpeed).Within(0.01f));
            Assert.That(model.Gait, Is.EqualTo(MovementGait.Walk));
        }

        [Test]
        public void BackwardsAndStrafingAreSlowerThanForward()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            Run(model, new MovementInput { Move = new Vec2(0f, -1f) }, 1.5f);
            float back = model.LocalVelocity.magnitude;
            Run(model, new MovementInput { Move = new Vec2(1f, 0f) }, 1.5f);
            float strafe = model.LocalVelocity.magnitude;
            Assert.That(back, Is.LessThan(strafe));
            Assert.That(strafe, Is.LessThan(model.Config.WalkSpeed));
        }

        [Test]
        public void SprintDrainsStaminaUntilExhaustedThenRecovers()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            var sprint = new MovementInput { Move = new Vec2(0f, 1f), SprintHeld = true };
            Run(model, sprint, 1f);
            Assert.That(model.Gait, Is.EqualTo(MovementGait.Sprint));
            Run(model, sprint, 12f);
            Assert.That(model.IsExhausted, Is.True);
            Assert.That(model.Gait, Is.EqualTo(MovementGait.Walk), "exhausted player cannot sprint");
            Run(model, new MovementInput(), 4f);
            Assert.That(model.IsExhausted, Is.False);
            Assert.That(model.Stamina01, Is.GreaterThan(model.Config.ExhaustionRecoverThreshold));
        }

        [Test]
        public void SprintIsOnlyPossibleWhenMovingForward()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            Run(model, new MovementInput { Move = new Vec2(0f, -1f), SprintHeld = true }, 1f);
            Assert.That(model.Gait, Is.Not.EqualTo(MovementGait.Sprint));
        }

        [Test]
        public void CrouchToggleLowersHeightAndCannotStandUnderCeiling()
        {
            var model = new PlayerMovementModel(new MovementConfig()) { CrouchToggleMode = true };
            Run(model, new MovementInput { CrouchPressed = true }, Dt);
            Run(model, new MovementInput(), 1f);
            Assert.That(model.Stance, Is.EqualTo(PlayerStance.Crouching));
            Assert.That(model.CurrentHeight, Is.EqualTo(model.Config.CrouchingHeight).Within(0.01f));

            Run(model, new MovementInput { CrouchPressed = true }, Dt, canStand: false);
            Run(model, new MovementInput(), 0.5f, canStand: false);
            Assert.That(model.Stance, Is.EqualTo(PlayerStance.Crouching), "blocked by the ceiling");
        }

        [Test]
        public void HoldCrouchModeStandsUpOnRelease()
        {
            var model = new PlayerMovementModel(new MovementConfig()) { CrouchToggleMode = false };
            Run(model, new MovementInput { CrouchHeld = true }, 0.5f);
            Assert.That(model.Stance, Is.EqualTo(PlayerStance.Crouching));
            Run(model, new MovementInput(), 0.5f);
            Assert.That(model.Stance, Is.EqualTo(PlayerStance.Standing));
        }

        [Test]
        public void FootstepNoiseDependsOnGait()
        {
            float Max(MovementInput input)
            {
                var model = new PlayerMovementModel(new MovementConfig());
                float max = 0f;
                int steps = 0;
                Run(model, input, 4f, s => { max = MathX.Max(max, s.NoiseRadius); steps++; });
                Assert.That(steps, Is.GreaterThan(2));
                return max;
            }

            float sneak = Max(new MovementInput { Move = Vec2.up, SneakHeld = true });
            float walk = Max(new MovementInput { Move = Vec2.up });
            float sprint = Max(new MovementInput { Move = Vec2.up, SprintHeld = true });
            Assert.That(sneak, Is.LessThan(walk));
            Assert.That(walk, Is.LessThan(sprint));
        }

        [Test]
        public void StandingStillMakesNoFootsteps()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            int steps = 0;
            Run(model, new MovementInput(), 3f, _ => steps++);
            Assert.That(steps, Is.Zero);
        }

        [Test]
        public void FootstepsAlternateFeet()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            var feet = new System.Collections.Generic.List<bool>();
            Run(model, new MovementInput { Move = Vec2.up }, 3f, s => feet.Add(s.LeftFoot));
            for (int i = 1; i < feet.Count; i++)
            {
                Assert.That(feet[i], Is.Not.EqualTo(feet[i - 1]));
            }
        }

        [Test]
        public void JumpCostsStaminaAndRequiresGroundAndStanding()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            model.Tick(new MovementInput { JumpPressed = true }, MovementEnvironment.GroundedDefault(0f), Dt, out _, out float v);
            Assert.That(v, Is.GreaterThan(2.5f).And.LessThan(3.2f));
            Assert.That(model.Stamina01, Is.LessThan(1f));

            var air = MovementEnvironment.GroundedDefault(0f);
            air.IsGrounded = false;
            model.Tick(new MovementInput { JumpPressed = true }, air, Dt, out _, out v);
            Assert.That(v, Is.Zero);
        }

        [Test]
        public void FractureImpairmentPreventsSprintAndSlowsDown()
        {
            var model = new PlayerMovementModel(new MovementConfig())
            {
                Impairment = new MovementImpairment { SpeedMultiplier = 0.7f, CanSprint = false, CanJump = false, Limp01 = 1f, StaminaRegenMultiplier = 1f }
            };
            Run(model, new MovementInput { Move = Vec2.up, SprintHeld = true }, 2f);
            Assert.That(model.Gait, Is.EqualTo(MovementGait.Walk));
            Assert.That(model.LocalVelocity.y, Is.EqualTo(model.Config.WalkSpeed * 0.7f).Within(0.02f));
        }

        [Test]
        public void LandingProducesLoudFootstep()
        {
            var model = new PlayerMovementModel(new MovementConfig());
            var env = MovementEnvironment.GroundedDefault(0f);
            env.JustLanded = true;
            env.LandingSpeed = 6f;
            model.Tick(new MovementInput(), env, Dt, out FootstepInfo? step, out _);
            Assert.That(step.HasValue && step.Value.IsLanding, Is.True);
            Assert.That(step.Value.NoiseRadius, Is.GreaterThan(model.Config.WalkNoise));
        }

        [Test]
        public void SprintToggleEndsWhenPlayerStops()
        {
            var model = new PlayerMovementModel(new MovementConfig()) { SprintToggleMode = true };
            Run(model, new MovementInput { Move = Vec2.up, SprintPressed = true }, Dt);
            Run(model, new MovementInput { Move = Vec2.up }, 1f);
            Assert.That(model.Gait, Is.EqualTo(MovementGait.Sprint));
            Run(model, new MovementInput(), 0.2f);
            Run(model, new MovementInput { Move = Vec2.up }, 0.5f);
            Assert.That(model.Gait, Is.EqualTo(MovementGait.Walk));
        }
    }
}

namespace HollowBelow.Gameplay.Tests
{
    public sealed class SurfaceAcousticsTests
    {
        [NUnit.Framework.Test]
        public void MapsPhysicsMaterialsToSurfacesNoiseAndCues()
        {
            NUnit.Framework.Assert.That(HollowBelow.Gameplay.Player.SurfaceAcoustics.SurfaceFromMaterialName("PM_Metal_Grate"), NUnit.Framework.Is.EqualTo("surface.metal_grate"));
            NUnit.Framework.Assert.That(HollowBelow.Gameplay.Player.SurfaceAcoustics.SurfaceFromMaterialName("PM_Carpet (Instance)"), NUnit.Framework.Is.EqualTo("surface.carpet"));
            NUnit.Framework.Assert.That(HollowBelow.Gameplay.Player.SurfaceAcoustics.SurfaceFromMaterialName("Rubber"), NUnit.Framework.Is.EqualTo("surface.concrete"));
            NUnit.Framework.Assert.That(HollowBelow.Gameplay.Player.SurfaceAcoustics.NoiseMultiplier("surface.carpet"), NUnit.Framework.Is.LessThan(1f));
            NUnit.Framework.Assert.That(HollowBelow.Gameplay.Player.SurfaceAcoustics.NoiseMultiplier("surface.glass_debris"), NUnit.Framework.Is.GreaterThan(1.5f));
            NUnit.Framework.Assert.That(HollowBelow.Gameplay.Player.SurfaceAcoustics.FootstepCue("surface.metal_grate"), NUnit.Framework.Is.EqualTo("sfx.footstep.metal_grate"));
        }
    }
}
