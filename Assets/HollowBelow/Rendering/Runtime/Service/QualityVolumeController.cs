using HollowBelow.Rendering.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// High-priority global volume that only carries *quality* overrides. Art direction
    /// (tonemapping, grading, exposure, vignette, grain, bloom intensity) lives in the visual
    /// profile volumes authored by art. This volume never changes the look of an effect that is
    /// on – it only switches effects off or changes their sampling quality.
    /// </summary>
    public sealed class QualityVolumeController
    {
        public const float Priority = 1000f;

        GameObject m_Root;
        VolumeProfile m_Profile;
        Bloom m_Bloom;
        DepthOfField m_Dof;
        MotionBlur m_MotionBlur;

        public void Create()
        {
            if (m_Root != null) return;
            m_Root = new GameObject("[HollowBelow] Quality Volume");
            m_Root.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            Object.DontDestroyOnLoad(m_Root);

            m_Profile = ScriptableObject.CreateInstance<VolumeProfile>();
            m_Profile.name = "HB Runtime Quality Overrides";
            m_Profile.hideFlags = HideFlags.DontSave;
            m_Bloom = m_Profile.Add<Bloom>();
            m_Dof = m_Profile.Add<DepthOfField>();
            m_MotionBlur = m_Profile.Add<MotionBlur>();

            var volume = m_Root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = Priority;
            volume.weight = 1f;
            volume.sharedProfile = m_Profile;
        }

        public void Destroy()
        {
            if (m_Root != null) Object.Destroy(m_Root);
            if (m_Profile != null) Object.Destroy(m_Profile);
            m_Root = null;
            m_Profile = null;
        }

        public void Apply(GraphicsSettingsData s)
        {
            if (m_Profile == null) Create();

            // Bloom: off -> force intensity 0; on -> keep art intensity, set sampling quality.
            m_Bloom.intensity.overrideState = !s.bloom;
            m_Bloom.intensity.value = 0f;
            m_Bloom.highQualityFiltering.Override(s.bloomHighQuality);
            m_Bloom.downscale.Override(s.bloomHighQuality ? BloomDownscaleMode.Half : BloomDownscaleMode.Quarter);
            m_Bloom.maxIterations.Override(s.bloomHighQuality ? 6 : 5);

            // Depth of field: off -> mode Off; on -> art decides mode/focus, quality sets sampling.
            m_Dof.mode.overrideState = !s.depthOfField;
            m_Dof.mode.value = DepthOfFieldMode.Off;
            m_Dof.highQualitySampling.Override(s.depthOfFieldHighQuality);

            // Motion blur is a player option (accessibility): off -> intensity 0.
            m_MotionBlur.intensity.overrideState = !s.motionBlur;
            m_MotionBlur.intensity.value = 0f;
            var quality = s.motionBlurQuality == EffectQuality.High ? MotionBlurQuality.High
                        : s.motionBlurQuality == EffectQuality.Medium ? MotionBlurQuality.Medium
                        : MotionBlurQuality.Low;
            m_MotionBlur.quality.Override(quality);
        }
    }
}
