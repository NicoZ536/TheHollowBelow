// Engine-free math for the gameplay-ai Domain assemblies (noEngineReferences, ARCHITECTURE §3.2).
// Semantics mirror UnityEngine.Vector2/Vector3/Mathf so domain rules read like engine code; the Runtime layer converts
// with VecConversions (Vec3 <-> UnityEngine.Vector3). Only members the domain needs are provided.
using System;

namespace HollowBelow.Gameplay
{
    /// <summary>2D vector (x = right, y = forward for planar input).</summary>
    public struct Vec2 : IEquatable<Vec2>
    {
        public float x;
        public float y;

        public Vec2(float x, float y) { this.x = x; this.y = y; }

        public static Vec2 zero => new Vec2(0f, 0f);
        public static Vec2 one => new Vec2(1f, 1f);
        public static Vec2 up => new Vec2(0f, 1f);
        public static Vec2 right => new Vec2(1f, 0f);

        public float sqrMagnitude => x * x + y * y;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);

        public Vec2 normalized
        {
            get
            {
                float m = magnitude;
                return m > 1e-5f ? new Vec2(x / m, y / m) : zero;
            }
        }

        public static Vec2 ClampMagnitude(Vec2 v, float max) => v.sqrMagnitude > max * max ? v.normalized * max : v;

        public static float Dot(Vec2 a, Vec2 b) => a.x * b.x + a.y * b.y;

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.x + b.x, a.y + b.y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.x - b.x, a.y - b.y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.x, -a.y);
        public static Vec2 operator *(Vec2 a, float d) => new Vec2(a.x * d, a.y * d);
        public static Vec2 operator *(float d, Vec2 a) => new Vec2(a.x * d, a.y * d);
        public static Vec2 operator /(Vec2 a, float d) => new Vec2(a.x / d, a.y / d);
        public static bool operator ==(Vec2 a, Vec2 b) => (a - b).sqrMagnitude < 9.99999944e-11f;
        public static bool operator !=(Vec2 a, Vec2 b) => !(a == b);

        public bool Equals(Vec2 other) => x.Equals(other.x) && y.Equals(other.y);
        public override bool Equals(object obj) => obj is Vec2 o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public override string ToString() => $"({x:F2}, {y:F2})";
    }

    /// <summary>3D vector in Unity's left-handed, Y-up convention (meters).</summary>
    public struct Vec3 : IEquatable<Vec3>
    {
        public const float kEpsilon = 1e-5f;

        public float x;
        public float y;
        public float z;

        public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }

        public Vec3(float x, float y) { this.x = x; this.y = y; z = 0f; }

        public static Vec3 zero => new Vec3(0f, 0f, 0f);
        public static Vec3 one => new Vec3(1f, 1f, 1f);
        public static Vec3 up => new Vec3(0f, 1f, 0f);
        public static Vec3 down => new Vec3(0f, -1f, 0f);
        public static Vec3 forward => new Vec3(0f, 0f, 1f);
        public static Vec3 back => new Vec3(0f, 0f, -1f);
        public static Vec3 right => new Vec3(1f, 0f, 0f);
        public static Vec3 left => new Vec3(-1f, 0f, 0f);

        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);

        public Vec3 normalized => Normalize(this);

        public static Vec3 Normalize(Vec3 v)
        {
            float m = v.magnitude;
            return m > kEpsilon ? v / m : zero;
        }

        public void Normalize() => this = Normalize(this);

        public static float Dot(Vec3 a, Vec3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

        public static Vec3 Cross(Vec3 a, Vec3 b) =>
            new Vec3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

        public static float Distance(Vec3 a, Vec3 b) => (a - b).magnitude;

        public static float Angle(Vec3 from, Vec3 to)
        {
            float denominator = (float)Math.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (denominator < 1e-15f)
            {
                return 0f;
            }

            float dot = MathX.Clamp(Dot(from, to) / denominator, -1f, 1f);
            return (float)Math.Acos(dot) * MathX.Rad2Deg;
        }

        public static float SignedAngle(Vec3 from, Vec3 to, Vec3 axis)
        {
            float unsigned = Angle(from, to);
            float sign = Math.Sign(Dot(axis, Cross(from, to)));
            return unsigned * (sign == 0f ? 1f : sign);
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t)
        {
            t = MathX.Clamp01(t);
            return new Vec3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }

        public static Vec3 MoveTowards(Vec3 current, Vec3 target, float maxDistanceDelta)
        {
            Vec3 delta = target - current;
            float distance = delta.magnitude;
            if (distance <= maxDistanceDelta || distance < float.Epsilon)
            {
                return target;
            }

            return current + delta / distance * maxDistanceDelta;
        }

        public static Vec3 ClampMagnitude(Vec3 v, float max) => v.sqrMagnitude > max * max ? v.normalized * max : v;

        public static Vec3 ProjectOnPlane(Vec3 v, Vec3 planeNormal)
        {
            float sqr = Dot(planeNormal, planeNormal);
            if (sqr < float.Epsilon)
            {
                return v;
            }

            return v - planeNormal * (Dot(v, planeNormal) / sqr);
        }

        public static Vec3 Scale(Vec3 a, Vec3 b) => new Vec3(a.x * b.x, a.y * b.y, a.z * b.z);

        public static Vec3 Min(Vec3 a, Vec3 b) => new Vec3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));

        public static Vec3 Max(Vec3 a, Vec3 b) => new Vec3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.x, -a.y, -a.z);
        public static Vec3 operator *(Vec3 a, float d) => new Vec3(a.x * d, a.y * d, a.z * d);
        public static Vec3 operator *(float d, Vec3 a) => new Vec3(a.x * d, a.y * d, a.z * d);
        public static Vec3 operator /(Vec3 a, float d) => new Vec3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vec3 a, Vec3 b) => (a - b).sqrMagnitude < 9.99999944e-11f;
        public static bool operator !=(Vec3 a, Vec3 b) => !(a == b);

        public bool Equals(Vec3 other) => x.Equals(other.x) && y.Equals(other.y) && z.Equals(other.z);
        public override bool Equals(object obj) => obj is Vec3 o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(x, y, z);
        public override string ToString() => $"({x:F2}, {y:F2}, {z:F2})";
    }

    /// <summary>Float math helpers with UnityEngine.Mathf semantics.</summary>
    public static class MathX
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;
        public const float Epsilon = float.Epsilon;
        public const float Infinity = float.PositiveInfinity;

        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int v) => Math.Abs(v);
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;

        public static float Max(params float[] values)
        {
            if (values.Length == 0) { return 0f; }
            float m = values[0];
            for (int i = 1; i < values.Length; i++) { if (values[i] > m) { m = values[i]; } }
            return m;
        }

        public static float Min(params float[] values)
        {
            if (values.Length == 0) { return 0f; }
            float m = values[0];
            for (int i = 1; i < values.Length; i++) { if (values[i] < m) { m = values[i]; } }
            return m;
        }
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Exp(float p) => (float)Math.Exp(p);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);

        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        public static float Clamp01(float value) => Clamp(value, 0f, 1f);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;

        public static float InverseLerp(float a, float b, float value) => a != b ? Clamp01((value - a) / (b - a)) : 0f;

        public static float MoveTowards(float current, float target, float maxDelta) =>
            Abs(target - current) <= maxDelta ? target : current + Sign(target - current) * maxDelta;

        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);

        public static float DeltaAngle(float current, float target)
        {
            float delta = Repeat(target - current, 360f);
            if (delta > 180f)
            {
                delta -= 360f;
            }

            return delta;
        }

        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float delta = DeltaAngle(current, target);
            if (-maxDelta < delta && delta < maxDelta)
            {
                return target;
            }

            return MoveTowards(current, current + delta, maxDelta);
        }

        public static float SmoothStep(float from, float to, float t)
        {
            t = Clamp01(t);
            t = -2f * t * t * t + 3f * t * t;
            return to * t + from * (1f - t);
        }

        public static bool Approximately(float a, float b) =>
            Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), Epsilon * 8f);

        /// <summary>Deterministic 2D gradient noise in [0,1] (same contract as Mathf.PerlinNoise, not bit-identical).</summary>
        public static float PerlinNoise(float x, float y)
        {
            int xi = FloorToInt(x), yi = FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = Fade(xf), v = Fade(yf);
            float n00 = Grad(Hash(xi, yi), xf, yf);
            float n10 = Grad(Hash(xi + 1, yi), xf - 1f, yf);
            float n01 = Grad(Hash(xi, yi + 1), xf, yf - 1f);
            float n11 = Grad(Hash(xi + 1, yi + 1), xf - 1f, yf - 1f);
            float nx0 = LerpUnclamped(n00, n10, u);
            float nx1 = LerpUnclamped(n01, n11, u);
            return Clamp01(LerpUnclamped(nx0, nx1, v) * 0.5f + 0.5f);
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static int Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return h ^ (h >> 16);
            }
        }

        private static float Grad(int hash, float x, float y)
        {
            switch (hash & 3)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                default: return -x - y;
            }
        }
    }
}
