using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// High-priority global volume that only carries *quality* and *player* overrides. Art direction (tonemapping,
    /// grading, exposure, vignette, grain, bloom intensity) lives in the visual profile volumes. This volume never changes
    /// the look of an effect that is on – it switches effects off, changes their sampling quality, or applies the
    /// player's brightness calibration (which replaces the art exposure when not neutral: known limitation, see docs).
    /// </summary>
    public sealed class QualityVolumeController
    {
        public const float Priority = 1000f;

        GameObject m_Root;
        VolumeProfile m_Profile;
        Bloom m_Bloom;
        DepthOfField m_Dof;
        MotionBlur m_MotionBlur;
        FilmGrain m_Grain;
        ColorAdjustments m_Color;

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
            m_Grain = m_Profile.Add<FilmGrain>();
            m_Color = m_Profile.Add<ColorAdjustments>();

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

            // Film grain: tier (off on Low) and player option gfx.film_grain; on -> art keeps its intensity.
            m_Grain.intensity.overrideState = !s.filmGrain;
            m_Grain.intensity.value = 0f;

            // Display calibration gfx.brightness (0.5..1.5) as post exposure. Only overridden when not neutral,
            // so the art-directed exposure of level volumes stays untouched at the default.
            bool neutral = s.brightness > 0.999f && s.brightness < 1.001f;
            m_Color.postExposure.overrideState = !neutral;
            m_Color.postExposure.value = neutral ? 0f : Mathf.Log(s.brightness, 2f);
        }
    }
}
