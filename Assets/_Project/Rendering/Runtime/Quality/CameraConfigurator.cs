using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Applies per-camera settings (AA, TAA/STP quality, SSAO renderer variant) to every game camera right before it
    /// renders, without <c>Camera.main</c> polling or <c>Find*</c>: hooks <see cref="RenderPipelineManager.beginCameraRendering"/>
    /// and re-applies only when the settings version changed. Also remembers the main game camera for the light budget.
    /// </summary>
    public sealed class CameraConfigurator
    {
        readonly UrpSettingsApplier m_Applier;
        readonly Dictionary<int, int> m_AppliedVersion = new Dictionary<int, int>(8);
        int m_Version = 1;
        bool m_Enabled;

        public CameraConfigurator(UrpSettingsApplier applier)
        {
            m_Applier = applier;
        }

        /// <summary>Last rendered game camera tagged MainCamera (null before the first frame).</summary>
        public Camera MainCamera { get; private set; }

        public void Enable()
        {
            if (m_Enabled) return;
            m_Enabled = true;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        public void Disable()
        {
            if (!m_Enabled) return;
            m_Enabled = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        /// <summary>Settings changed: every camera gets them again on its next render.</summary>
        public void Invalidate()
        {
            m_Version++;
            if (m_AppliedVersion.Count > 32) m_AppliedVersion.Clear(); // drop destroyed cameras occasionally
        }

        void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game) return;
            if (camera.CompareTag("MainCamera")) MainCamera = camera;
            int id = camera.GetInstanceID();
            if (m_AppliedVersion.TryGetValue(id, out int applied) && applied == m_Version) return;
            m_AppliedVersion[id] = m_Version;
            var settings = RenderingQualityState.Current;
            if (settings != null) m_Applier.ApplyCamera(camera, settings);
        }
    }
}
