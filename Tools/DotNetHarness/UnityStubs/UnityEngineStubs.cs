// Minimal compile-time stand-ins for the few UnityEngine types that HollowBelow.Contracts may use
// (ADR-005: Vector3, Quaternion, Transform). Used ONLY by the .NET harness; never shipped.
// Do not extend this file to make engine-dependent gameplay code compile here: such code belongs in
// Unity EditMode/PlayMode tests. Extending it requires a lead-architecture decision.
namespace UnityEngine
{
    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 zero => new Vector3(0f, 0f, 0f);
    }

    public struct Quaternion
    {
        public float x;
        public float y;
        public float z;
        public float w;

        public Quaternion(float x, float y, float z, float w)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.w = w;
        }

        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
    }

    public class Object
    {
    }

    public class Component : Object
    {
    }

    public class Transform : Component
    {
    }
}

namespace UnityEngine.Scripting
{
    /// <summary>Stub of Unity's linker attribute (installer classes are preserved for reflection).</summary>
    [System.AttributeUsage(System.AttributeTargets.All, Inherited = false)]
    public sealed class PreserveAttribute : System.Attribute
    {
    }
}
