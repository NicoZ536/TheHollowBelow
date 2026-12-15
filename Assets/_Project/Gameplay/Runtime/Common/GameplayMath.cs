using UnityEngine;

namespace HollowBelow.Gameplay
{
    /// <summary>Frame-rate independent smoothing and small geometry helpers shared by gameplay and AI.</summary>
    public static class GameplayMath
    {
        /// <summary>
        /// Exponential smoothing that behaves identically at 30 and 120 FPS.
        /// <paramref name="sharpness"/> is the convergence rate per second (≈ 1/time-constant).
        /// </summary>
        public static float Damp(float current, float target, float sharpness, float deltaTime)
        {
            if (sharpness <= 0f || deltaTime <= 0f)
            {
                return sharpness <= 0f ? target : current;
            }

            return Mathf.LerpUnclamped(target, current, Mathf.Exp(-sharpness * deltaTime));
        }

        public static Vector3 Damp(Vector3 current, Vector3 target, float sharpness, float deltaTime)
        {
            if (sharpness <= 0f)
            {
                return target;
            }

            if (deltaTime <= 0f)
            {
                return current;
            }

            float t = 1f - Mathf.Exp(-sharpness * deltaTime);
            return current + (target - current) * t;
        }

        public static Vector2 Damp(Vector2 current, Vector2 target, float sharpness, float deltaTime)
        {
            if (sharpness <= 0f)
            {
                return target;
            }

            if (deltaTime <= 0f)
            {
                return current;
            }

            float t = 1f - Mathf.Exp(-sharpness * deltaTime);
            return current + (target - current) * t;
        }

        /// <summary>Horizontal (XZ) distance.</summary>
        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Yaw in degrees (0 = +Z, 90 = +X) of a direction; 0 for zero vectors.</summary>
        public static float YawOf(Vector3 direction)
        {
            if (direction.x * direction.x + direction.z * direction.z < 1e-8f)
            {
                return 0f;
            }

            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        /// <summary>Unit direction on the XZ plane for a yaw in degrees.</summary>
        public static Vector3 DirectionFromYaw(float yawDegrees)
        {
            float rad = yawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        }

        /// <summary>Rotates a local planar input (x = right, y = forward) into world space using a yaw.</summary>
        public static Vector3 LocalPlanarToWorld(Vector2 local, float yawDegrees)
        {
            Vector3 forward = DirectionFromYaw(yawDegrees);
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            return right * local.x + forward * local.y;
        }

        /// <summary>Angle in degrees between a direction and the vector from origin to target (full 3D).</summary>
        public static float AngleTo(Vector3 origin, Vector3 forward, Vector3 target)
        {
            Vector3 to = target - origin;
            return to.sqrMagnitude < 1e-8f ? 0f : Vector3.Angle(forward, to);
        }

        public static float Remap(float value, float inMin, float inMax, float outMin, float outMax)
        {
            float t = Mathf.InverseLerp(inMin, inMax, value);
            return Mathf.LerpUnclamped(outMin, outMax, t);
        }
    }
}

namespace HollowBelow.Gameplay
{
    /// <summary>Process-independent string hashing (string.GetHashCode is randomized per process on .NET).</summary>
    public static class StableHash
    {
        public static int Fnv1a(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                if (value != null)
                {
                    foreach (char c in value)
                    {
                        hash ^= c;
                        hash *= 16777619;
                    }
                }

                return (int)hash;
            }
        }
    }
}
