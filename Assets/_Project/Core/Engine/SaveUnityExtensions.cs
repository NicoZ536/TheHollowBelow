using HollowBelow.Core.Save;
using UnityEngine;

namespace HollowBelow.Core.Engine
{
    /// <summary>Helpers to store Unity math types as flat float keys ("&lt;key&gt;.x", "&lt;key&gt;.y" ...).</summary>
    public static class SaveUnityExtensions
    {
        public static void WriteVector3(this ISaveWriter writer, string key, Vector3 value)
        {
            writer.WriteFloat(key + ".x", value.x);
            writer.WriteFloat(key + ".y", value.y);
            writer.WriteFloat(key + ".z", value.z);
        }

        public static bool TryReadVector3(this ISaveReader reader, string key, out Vector3 value)
        {
            if (reader.TryGetFloat(key + ".x", out float x) &&
                reader.TryGetFloat(key + ".y", out float y) &&
                reader.TryGetFloat(key + ".z", out float z))
            {
                value = new Vector3(x, y, z);
                return true;
            }

            value = default;
            return false;
        }

        public static void WriteQuaternion(this ISaveWriter writer, string key, Quaternion value)
        {
            writer.WriteFloat(key + ".x", value.x);
            writer.WriteFloat(key + ".y", value.y);
            writer.WriteFloat(key + ".z", value.z);
            writer.WriteFloat(key + ".w", value.w);
        }

        public static bool TryReadQuaternion(this ISaveReader reader, string key, out Quaternion value)
        {
            if (reader.TryGetFloat(key + ".x", out float x) &&
                reader.TryGetFloat(key + ".y", out float y) &&
                reader.TryGetFloat(key + ".z", out float z) &&
                reader.TryGetFloat(key + ".w", out float w))
            {
                value = new Quaternion(x, y, z, w);
                return true;
            }

            value = Quaternion.identity;
            return false;
        }
    }
}
