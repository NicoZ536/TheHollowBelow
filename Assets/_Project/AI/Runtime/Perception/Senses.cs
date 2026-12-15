using System.Collections.Generic;
using HollowBelow.Contracts.Perception;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using UnityEngine;

namespace HollowBelow.AI.Perception
{
    /// <summary>
    /// Vision: view cone with peripheral falloff, darkness (the player is hard to see unless lit — their own flashlight
    /// makes them visible), stance and motion. Returns visibility 0..1 (multiplied into suspicion gain per second).
    /// </summary>
    public static class SightSense
    {
        public static float Evaluate(Vector3 eye, Vector3 forward, in PlayerSignature player, SensesConfig senses, IPerceptionWorld world, float perceptionMultiplier, bool hidingEntryWitnessed)
        {
            if (!senses.SightEnabled || !player.IsAlive)
            {
                return 0f;
            }

            if (player.IsHidden && !hidingEntryWitnessed)
            {
                return 0f;
            }

            Vector3 target = player.Chest;
            Vector3 toTarget = target - eye;
            float distance = toTarget.magnitude;
            if (distance < 0.01f)
            {
                return 1f;
            }

            float angle = Vector3.Angle(GameplayMath.Flatten(forward), GameplayMath.Flatten(toTarget));
            float angleFactor;
            if (angle <= senses.FieldOfViewDegrees * 0.5f)
            {
                angleFactor = 1f;
            }
            else if (angle <= senses.PeripheralFieldOfViewDegrees * 0.5f)
            {
                angleFactor = senses.PeripheralFactor;
            }
            else
            {
                return 0f;
            }

            float ambient = world.GetAmbientLight(target);
            float illumination = Mathf.Max(ambient, player.FlashlightOn ? 0.6f + 0.4f * player.FlashlightIntensity01 : 0f);
            float range = Mathf.Lerp(senses.DarkVisionRange, senses.SightRange, Mathf.Clamp01(illumination)) * Mathf.Max(0.1f, perceptionMultiplier);
            bool near = distance <= senses.NearSightRange * perceptionMultiplier && angleFactor >= 1f;
            if (!near && distance > range)
            {
                return 0f;
            }

            if (!world.HasLineOfSight(eye, target))
            {
                return 0f;
            }

            if (near)
            {
                return 1f;
            }

            float distanceFactor = Mathf.Pow(1f - distance / range, 0.7f);
            float stance = player.IsCrouching ? 0.65f : 1f;
            float speed = GameplayMath.Flatten(player.Velocity).magnitude;
            float motion = speed < 0.2f ? 0.7f : Mathf.Lerp(1f, 1.3f, Mathf.Clamp01((speed - 1.5f) / 2.5f));
            return Mathf.Clamp01(distanceFactor * angleFactor * stance * motion);
        }
    }

    /// <summary>
    /// Hearing: compares the noise radius (scaled by creature sensitivity) with the occlusion-weighted distance.
    /// Returns the perceived strength 0..1 and a position estimate that gets less precise with weaker sounds.
    /// </summary>
    public static class HearingSense
    {
        public const float OcclusionDistancePenalty = 2.5f;

        public static bool TryHear(in NoiseEvent noise, Vector3 earPosition, SensesConfig senses, IPerceptionWorld world, float perceptionMultiplier,
            IRandomSource random, out float strength01, out Vector3 estimatedPosition)
        {
            strength01 = 0f;
            estimatedPosition = noise.Position;
            float effectiveRadius = noise.RadiusMeters * senses.HearingMultiplier * senses.CategoryMultiplier(noise.Category) * Mathf.Max(0.1f, perceptionMultiplier);
            if (effectiveRadius <= 0.01f)
            {
                return false;
            }

            float distance = Vector3.Distance(earPosition, noise.Position);
            if (distance > effectiveRadius * (1f + OcclusionDistancePenalty))
            {
                return false; // cannot be heard even without walls: skip the occlusion query
            }

            float occlusion = Mathf.Clamp01(world.GetSoundOcclusion(noise.Position, earPosition));
            float effectiveDistance = distance * (1f + occlusion * OcclusionDistancePenalty);
            float strength = 1f - effectiveDistance / effectiveRadius;
            if (strength <= senses.HearingThreshold)
            {
                return false;
            }

            strength01 = Mathf.Clamp01(strength);

            // Weak sounds are localized poorly: creatures go to roughly the right area, not the exact spot.
            float error = (1f - strength01) * Mathf.Min(4f, distance * 0.3f);
            if (error > 0.05f && random != null)
            {
                float angle = random.Range(0f, Mathf.PI * 2f);
                float r = random.Range(0f, error);
                estimatedPosition = noise.Position + new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
            }

            return true;
        }
    }

    /// <summary>Notices the player's flashlight beam (pointed at/near the creature) even without seeing the player.</summary>
    public static class LightSense
    {
        public static float Evaluate(Vector3 creatureEye, in PlayerSignature player, SensesConfig senses, IPerceptionWorld world)
        {
            if (!senses.NoticesLight || !player.FlashlightOn || player.FlashlightIntensity01 < 0.2f)
            {
                return 0f;
            }

            Vector3 toCreature = creatureEye - player.EyePosition;
            float distance = toCreature.magnitude;
            if (distance > senses.LightNoticeRange || distance < 0.01f)
            {
                return 0f;
            }

            float angle = Vector3.Angle(player.FlashlightDirection, toCreature);
            if (angle > senses.BeamConeDegrees)
            {
                return 0f;
            }

            if (!world.HasLineOfSight(player.EyePosition, creatureEye))
            {
                return 0f;
            }

            return Mathf.Clamp01((1f - angle / senses.BeamConeDegrees) * (1f - distance / senses.LightNoticeRange) * player.FlashlightIntensity01 + 0.2f);
        }
    }

    /// <summary>What the player can see: used by the Watcher (moves only unobserved) and by stalking/horror placement.</summary>
    public static class PlayerView
    {
        /// <summary>
        /// True if <paramref name="point"/> is inside the player's camera view, not occluded, and lit enough to be
        /// noticed (darkness hides things beyond a few meters unless the flashlight is on them).
        /// </summary>
        public static bool CanPlayerSee(in PlayerSignature player, Vector3 point, IPerceptionWorld world, float horizontalMarginDegrees = 10f)
        {
            if (!player.IsAlive)
            {
                return false;
            }

            if (player.IsHidden)
            {
                // Peeking through locker slits: narrow view straight ahead.
                horizontalMarginDegrees = -15f;
            }

            Vector3 to = point - player.EyePosition;
            float distance = to.magnitude;
            if (distance < 0.3f)
            {
                return true;
            }

            float vFov = player.CameraFovDegrees > 1f ? player.CameraFovDegrees : 70f;
            float hFov = vFov * 1.6f; // ~16:9
            float yawAngle = Vector3.Angle(GameplayMath.Flatten(player.Forward), GameplayMath.Flatten(to));
            if (yawAngle > hFov * 0.5f + horizontalMarginDegrees)
            {
                return false;
            }

            float lit = world.GetAmbientLight(point);
            if (player.FlashlightOn && player.FlashlightIntensity01 > 0.1f && distance < 20f)
            {
                float beamAngle = Vector3.Angle(player.FlashlightDirection, to);
                if (beamAngle < 25f)
                {
                    lit = Mathf.Max(lit, player.FlashlightIntensity01 * (1f - distance / 20f) + 0.3f);
                }
            }

            // In near-darkness, shapes are only visible close up.
            float visibleRange = Mathf.Lerp(4f, 60f, Mathf.Clamp01(lit));
            if (distance > visibleRange)
            {
                return false;
            }

            return world.HasLineOfSight(player.EyePosition, point);
        }
    }

    /// <summary>
    /// Remembers door states the creature has seen. A door that changed while the creature was not looking (and not
    /// because of the creature itself) is a clue that someone passed through.
    /// </summary>
    public sealed class DoorMemory
    {
        private readonly Dictionary<string, bool> _seenOpen = new Dictionary<string, bool>();
        private readonly List<OpenableModel> _buffer = new List<OpenableModel>();

        public float ObserveRadius { get; set; } = 14f;

        /// <summary>Updates memory with visible doors; returns true and the door position if a suspicious change was noticed.</summary>
        public bool Observe(Vector3 eye, IOpenableRegistry doors, IPerceptionWorld world, out Vector3 changedDoorPosition)
        {
            changedDoorPosition = default;
            if (doors == null)
            {
                return false;
            }

            bool found = false;
            doors.FindDoorsNear(eye, ObserveRadius, _buffer);
            foreach (OpenableModel door in _buffer)
            {
                if (string.IsNullOrEmpty(door.Id) || !world.HasLineOfSight(eye, door.Position + Vector3.up * 1.2f))
                {
                    continue;
                }

                bool open = door.IsOpen;
                if (_seenOpen.TryGetValue(door.Id, out bool remembered) && remembered != open && door.LastActor != OpenableActor.Enemy && !found)
                {
                    found = true;
                    changedDoorPosition = door.Position;
                }

                _seenOpen[door.Id] = open;
            }

            return found;
        }

        public void Forget() => _seenOpen.Clear();
    }
}
