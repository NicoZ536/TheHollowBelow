using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Acoustic surface types. Session 4 tags colliders with these (AcousticSurface component).</summary>
    public enum AcousticMaterialType
    {
        Air,
        Glass,
        Wood,
        Drywall,
        Metal,
        Concrete,
        Salt,
        Door,
        ShieldedWall,
        Fabric,
        Water
    }

    public struct AcousticMaterialProperties
    {
        /// <summary>Transmission loss through one layer, in dB (positive number).</summary>
        public float TransmissionLossDb;
        /// <summary>Multiplier applied to the low-pass cutoff per layer (0..1).</summary>
        public float LowPassFactor;

        public AcousticMaterialProperties(float transmissionLossDb, float lowPassFactor)
        {
            TransmissionLossDb = transmissionLossDb;
            LowPassFactor = lowPassFactor;
        }
    }

    /// <summary>Default acoustic properties. Values are design targets, tuned by ear in the vertical slice.</summary>
    public static class AcousticMaterials
    {
        private static readonly Dictionary<AcousticMaterialType, AcousticMaterialProperties> Table =
            new Dictionary<AcousticMaterialType, AcousticMaterialProperties>
            {
                { AcousticMaterialType.Air,          new AcousticMaterialProperties(0f, 1f) },
                { AcousticMaterialType.Fabric,       new AcousticMaterialProperties(2f, 0.8f) },
                { AcousticMaterialType.Glass,        new AcousticMaterialProperties(8f, 0.55f) },
                { AcousticMaterialType.Wood,         new AcousticMaterialProperties(10f, 0.4f) },
                { AcousticMaterialType.Door,         new AcousticMaterialProperties(12f, 0.35f) },
                { AcousticMaterialType.Drywall,      new AcousticMaterialProperties(14f, 0.3f) },
                { AcousticMaterialType.Metal,        new AcousticMaterialProperties(16f, 0.45f) },
                { AcousticMaterialType.Water,        new AcousticMaterialProperties(18f, 0.2f) },
                { AcousticMaterialType.Concrete,     new AcousticMaterialProperties(24f, 0.2f) },
                { AcousticMaterialType.Salt,         new AcousticMaterialProperties(28f, 0.15f) },
                { AcousticMaterialType.ShieldedWall, new AcousticMaterialProperties(60f, 0.05f) },
            };

        public static AcousticMaterialProperties Get(AcousticMaterialType type)
        {
            return Table.TryGetValue(type, out var props) ? props : Table[AcousticMaterialType.Concrete];
        }
    }

    /// <summary>Target occlusion values for one emitter.</summary>
    public struct OcclusionResult
    {
        public float VolumeDb;
        public float LowPassHz;
        public float ReverbSendDb;
        /// <summary>0..1, share of rays that were blocked.</summary>
        public float BlockedFraction;

        public static OcclusionResult Clear => new OcclusionResult { VolumeDb = 0f, LowPassHz = OcclusionModel.OpenCutoffHz, ReverbSendDb = 0f, BlockedFraction = 0f };
    }

    /// <summary>
    /// Converts ray hits into occlusion parameters. Several rays per emitter allow partial obstruction
    /// (a creature half behind a door frame sounds partly muffled, not fully).
    /// </summary>
    public static class OcclusionModel
    {
        public const float OpenCutoffHz = 22000f;
        public const float MinCutoffHz = 400f;
        public const float MaxLossDb = 60f;
        /// <summary>Occluded sounds are heard mostly via reflections: raise the reverb send.</summary>
        public const float MaxReverbBoostDb = 6f;

        /// <param name="rays">One list of hit materials per ray (empty list = clear ray).</param>
        /// <param name="strength">Event specific scaling (0..1).</param>
        public static OcclusionResult Evaluate(IReadOnlyList<IReadOnlyList<AcousticMaterialType>> rays, float strength)
        {
            if (rays == null || rays.Count == 0) return OcclusionResult.Clear;
            strength = AudioMath.Clamp01(strength);

            float lossSum = 0f;
            float cutoffFactorSum = 0f;
            int blocked = 0;
            for (int r = 0; r < rays.Count; r++)
            {
                float loss = 0f;
                float factor = 1f;
                var hits = rays[r];
                if (hits != null)
                {
                    for (int h = 0; h < hits.Count; h++)
                    {
                        var props = AcousticMaterials.Get(hits[h]);
                        loss += props.TransmissionLossDb;
                        factor *= props.LowPassFactor;
                    }
                }
                if (loss > 0.01f) blocked++;
                lossSum += Math.Min(loss, MaxLossDb);
                cutoffFactorSum += factor;
            }

            float averageLoss = lossSum / rays.Count * strength;
            float averageFactor = cutoffFactorSum / rays.Count;
            float cutoff = OpenCutoffHz * AudioMath.Lerp(1f, averageFactor, strength);
            float blockedFraction = blocked / (float)rays.Count;

            return new OcclusionResult
            {
                VolumeDb = -averageLoss,
                LowPassHz = Math.Max(MinCutoffHz, cutoff),
                ReverbSendDb = MaxReverbBoostDb * blockedFraction * strength,
                BlockedFraction = blockedFraction
            };
        }
    }

    /// <summary>Smooths occlusion changes so doors and corners never produce audible jumps.</summary>
    public sealed class OcclusionSmoother
    {
        private const float Tau = 0.15f;
        private bool _initialised;
        private OcclusionResult _current;

        public OcclusionResult Current => _current;

        public OcclusionResult Update(OcclusionResult target, float deltaTime)
        {
            if (!_initialised)
            {
                _current = target;
                _initialised = true;
                return _current;
            }
            _current.VolumeDb = AudioMath.ExpSmooth(_current.VolumeDb, target.VolumeDb, Tau, deltaTime);
            _current.ReverbSendDb = AudioMath.ExpSmooth(_current.ReverbSendDb, target.ReverbSendDb, Tau, deltaTime);
            _current.BlockedFraction = AudioMath.ExpSmooth(_current.BlockedFraction, target.BlockedFraction, Tau, deltaTime);
            // Smooth the cutoff in the log domain so the sweep sounds even.
            float currentLog = (float)Math.Log(_current.LowPassHz);
            float targetLog = (float)Math.Log(target.LowPassHz);
            _current.LowPassHz = (float)Math.Exp(AudioMath.ExpSmooth(currentLog, targetLog, Tau, deltaTime));
            return _current;
        }

        public void Reset() => _initialised = false;
    }

    /// <summary>
    /// Keeps the occlusion budget of ARCHITECTURE §10.9 (≤ 1 raycast per source every 100 ms) while still detecting
    /// partial obstruction: each update casts ONE ray with a rotating lateral offset (centre, left, right) and the
    /// model evaluates the three most recent rays together.
    /// </summary>
    public sealed class OcclusionRayHistory
    {
        public const int RayCount = 3;
        /// <summary>Lateral offsets in metres for the rotating ray (perpendicular to source→listener).</summary>
        public static readonly float[] LateralOffsets = { 0f, -0.6f, 0.6f };

        private readonly List<AcousticMaterialType>[] _rays = new List<AcousticMaterialType>[RayCount];
        private readonly IReadOnlyList<AcousticMaterialType>[] _view = new IReadOnlyList<AcousticMaterialType>[RayCount];
        private int _next;
        private int _filled;

        public OcclusionRayHistory()
        {
            for (int i = 0; i < RayCount; i++)
            {
                _rays[i] = new List<AcousticMaterialType>(4);
                _view[i] = _rays[i];
            }
        }

        /// <summary>Lateral offset to use for the next ray.</summary>
        public float NextLateralOffset => LateralOffsets[_next];

        /// <summary>Stores the hits of the ray just cast (cleared list = clear path). No allocation.</summary>
        public void Record(IReadOnlyList<AcousticMaterialType> hits, int hitCount)
        {
            var target = _rays[_next];
            target.Clear();
            int count = hits == null ? 0 : (hitCount < hits.Count ? hitCount : hits.Count);
            for (int i = 0; i < count; i++) target.Add(hits[i]);
            _next = (_next + 1) % RayCount;
            if (_filled < RayCount) _filled++;
        }

        /// <summary>Evaluates the recorded rays (only those recorded so far).</summary>
        public OcclusionResult Evaluate(float strength)
        {
            if (_filled == 0) return OcclusionResult.Clear;
            if (_filled == RayCount) return OcclusionModel.Evaluate(_view, strength);
            var partial = new IReadOnlyList<AcousticMaterialType>[_filled];
            for (int i = 0; i < _filled; i++) partial[i] = _view[i];
            return OcclusionModel.Evaluate(partial, strength);
        }

        public void Reset()
        {
            for (int i = 0; i < RayCount; i++) _rays[i].Clear();
            _next = 0;
            _filled = 0;
        }
    }
}
