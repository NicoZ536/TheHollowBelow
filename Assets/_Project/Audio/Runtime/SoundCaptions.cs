using HollowBelow.Core.Events;
using HollowBelow.Story;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Publishes sound captions (GDD §10, a11y.sound_captions) with a direction relative to the listener. The Story overlay
    /// localizes and shows them; uncertain (phantom) sources get a question mark and no direction claim beyond Ada's own.
    /// </summary>
    internal static class SoundCaptions
    {
        public const string Left = "cap.dir.left";
        public const string Right = "cap.dir.right";
        public const string Behind = "cap.dir.behind";
        public const string Ahead = "cap.dir.ahead";
        public const string Above = "cap.dir.above";
        public const string Below = "cap.dir.below";

        public static void Publish(IEventBus events, AudioCueService cues, string captionKey, Vector3 position, bool uncertain)
        {
            if (events == null || string.IsNullOrEmpty(captionKey)) return;
            string direction = string.Empty;
            if (!uncertain && cues.TryGetListener(out Vector3 listener, out Vector3 forward)) direction = DirectionKey(position - listener, forward);
            events.Publish(new SoundCaptionRaised(captionKey, direction, uncertain));
        }

        public static string DirectionKey(Vector3 offset, Vector3 forward)
        {
            if (offset.y > 2.5f && offset.y > new Vector3(offset.x, 0f, offset.z).magnitude) return Above;
            if (offset.y < -2.5f && -offset.y > new Vector3(offset.x, 0f, offset.z).magnitude) return Below;
            Vector3 flat = new Vector3(offset.x, 0f, offset.z);
            Vector3 fwd = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 0.01f || fwd.sqrMagnitude < 0.0001f) return string.Empty;
            flat = flat.normalized;
            fwd = fwd.normalized;
            float front = Vector3.Dot(flat, fwd);
            float side = Vector3.Dot(flat, Vector3.Cross(Vector3.up, fwd));
            if (front > 0.7f) return Ahead;
            if (front < -0.7f) return Behind;
            return side > 0f ? Right : Left;
        }
    }
}
