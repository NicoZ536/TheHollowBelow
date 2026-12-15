using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Rendering.Calibration
{
    /// <summary>
    /// Drives every moving element of the benchmark scene from a single benchmark clock, so a run
    /// always shows the same content at the same time regardless of frame rate.
    /// </summary>
    public sealed class BenchmarkAnimator : MonoBehaviour
    {
        struct Swing { public Transform t; public float amplitude, frequency; }
        struct Spin { public Transform t; public Vector3 axis; public float degreesPerSecond; }
        struct Creature { public Transform root; public Transform[] bones; public Vector3 center; public float radius, phase; }

        readonly List<Swing> m_Swings = new List<Swing>();
        readonly List<Spin> m_Spins = new List<Spin>();
        readonly List<Creature> m_Creatures = new List<Creature>();
        readonly List<ParticleSystem> m_Particles = new List<ParticleSystem>();
        Transform m_Camera;
        Transform m_Flashlight;

        /// <summary>Camera route: (position, look target) control points, traversed with uniform time per span.</summary>
        static readonly Vector3[] s_Path =
        {
            new Vector3(0f, 1.7f, 1.5f),  new Vector3(-2f, 1.7f, 8f),  new Vector3(1.5f, 1.8f, 15f), new Vector3(-1f, 1.7f, 22f),
            new Vector3(0f, 1.7f, 28f),   new Vector3(0.3f, 1.65f, 34f), new Vector3(-0.8f, 1.6f, 40f), new Vector3(0.8f, 1.65f, 46f),
            new Vector3(0f, 1.7f, 51f),   new Vector3(-1.5f, 1.7f, 58f), new Vector3(1.5f, 1.8f, 66f), new Vector3(-1f, 1.7f, 74f),
            new Vector3(0f, 1.7f, 81f),
        };

        static readonly Vector3[] s_Look =
        {
            new Vector3(-4f, 2.5f, 10f), new Vector3(6f, 2f, 14f),   new Vector3(-6f, 3f, 20f),  new Vector3(5f, 4f, 27f),
            new Vector3(0f, 1.5f, 36f),  new Vector3(-4f, 0.6f, 40f), new Vector3(4f, 0.8f, 45f),  new Vector3(-2f, 1f, 50f),
            new Vector3(0f, 2f, 60f),    new Vector3(5f, 1.5f, 64f),  new Vector3(-6f, 3f, 72f),  new Vector3(3f, 4f, 80f),
            new Vector3(0f, 3f, 84f),
        };

        public float CurrentTime { get; private set; }

        public void SetCamera(Transform camera, Transform flashlight)
        {
            m_Camera = camera;
            m_Flashlight = flashlight;
        }

        public void AddSwing(Transform t, float amplitudeDegrees, float frequency) => m_Swings.Add(new Swing { t = t, amplitude = amplitudeDegrees, frequency = frequency });
        public void AddSpin(Transform t, Vector3 axis, float dps) => m_Spins.Add(new Spin { t = t, axis = axis, degreesPerSecond = dps });
        public void AddCreature(Transform root, Transform[] bones, Vector3 center, float radius, float phase) =>
            m_Creatures.Add(new Creature { root = root, bones = bones, center = center, radius = radius, phase = phase });
        public void AddParticles(ParticleSystem ps) => m_Particles.Add(ps);

        /// <summary>Resets particles to an identical, pre-warmed state at the start of every run.</summary>
        public void ResetRun()
        {
            foreach (var ps in m_Particles)
            {
                if (ps == null) continue;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Simulate(2f, true, true, true);
                ps.Play(true);
            }
            Evaluate(0f, 1f);
        }

        /// <summary>Poses the whole scene for benchmark time <paramref name="t"/> of a run of length <paramref name="duration"/>.</summary>
        public void Evaluate(float t, float duration)
        {
            CurrentTime = t;
            foreach (var s in m_Swings)
                s.t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * s.frequency * Mathf.PI * 2f) * s.amplitude);
            foreach (var s in m_Spins)
                s.t.localRotation = Quaternion.AngleAxis(t * s.degreesPerSecond, s.axis);
            foreach (var c in m_Creatures)
            {
                float a = c.phase + t * 0.45f;
                c.root.localPosition = c.center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * c.radius;
                c.root.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                for (int b = 1; b < c.bones.Length; b++)
                    c.bones[b].localRotation = Quaternion.Euler(Mathf.Sin(t * 3.1f + b + c.phase) * 14f, 0f, Mathf.Sin(t * 2.3f + b * 0.7f) * 10f);
            }

            if (m_Camera == null) return;
            float u = Mathf.Clamp01(t / Mathf.Max(duration, 0.01f)) * (s_Path.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(u), s_Path.Length - 2);
            float f = u - i;
            Vector3 pos = CatmullRom(s_Path, i, f);
            Vector3 look = CatmullRom(s_Look, i, f);
            m_Camera.localPosition = pos;
            m_Camera.localRotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
            if (m_Flashlight != null)
            {
                // Deterministic hand sway.
                m_Flashlight.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.7f) * 2.5f + Mathf.Sin(t * 4.3f) * 0.6f, Mathf.Sin(t * 1.1f) * 3f, 0f);
            }
        }

        /// <summary>Segment index (0 hall, 1 dark storage, 2 atrium) of the camera at time t.</summary>
        public int SegmentAt()
        {
            if (m_Camera == null) return 0;
            float z = m_Camera.localPosition.z;
            return z < BenchmarkScene.HallEnd ? 0 : z < BenchmarkScene.DarkEnd ? 1 : 2;
        }

        static Vector3 CatmullRom(Vector3[] p, int i, float t)
        {
            Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
