// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Independent measurement instrument for benchmark validation and long-run tests.
// It deliberately does not reuse the game's own benchmark sampler: QA must be able to
// verify the benchmark system's claims with a separate measurement.
// Only compiled in the editor, development builds or with the THB_QA define.
using System;
using System.Collections.Generic;
using System.IO;
using HollowBelow.Core.Diagnostics;
using HollowBelow.QA.Perf;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace HollowBelow.QA.UnityIntegration
{
    /// <summary>Records one THB-PERF v1 row per frame. Create via <see cref="StartRecording"/>.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(int.MaxValue)]
    public sealed class PerfRecorder : MonoBehaviour
    {
        private const double BytesPerMb = 1024.0 * 1024.0;
        private const int FlushEveryFrames = 600;

        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private PerfLogWriter _writer;
        private FrameTimeStatistics _live;
        private int _framesSinceFlush;
        private bool _logErrors;

        public string OutputPath { get; private set; }
        public FrameTimeStatistics Live => _live;
        public event Action<PerfSample> SampleRecorded;

        public static PerfRecorder StartRecording(string outputPath, IReadOnlyDictionary<string, string> extraMetadata = null,
            bool logErrorsAsMarkers = true)
        {
            if (string.IsNullOrWhiteSpace(outputPath)) throw new ArgumentException("output path required", nameof(outputPath));
            string dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var go = new GameObject("[QA] PerfRecorder");
            DontDestroyOnLoad(go);
            var rec = go.AddComponent<PerfRecorder>();
            rec.OutputPath = outputPath;
            rec._live = new FrameTimeStatistics(3600);
            rec._writer = new PerfLogWriter(new StreamWriter(outputPath, false, new System.Text.UTF8Encoding(false)));
            rec._writer.WriteHeader(BuildMetadata(extraMetadata));
            rec._logErrors = logErrorsAsMarkers;
            if (logErrorsAsMarkers) Application.logMessageReceived += rec.OnLog;
            return rec;
        }

        public void Mark(string marker) => _writer?.Mark(marker);

        public void StopRecording()
        {
            if (_writer == null) return;
            if (_logErrors) Application.logMessageReceived -= OnLog;
            _writer.Mark("recording_end");
            WriteSample(Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime * 1000.0);
            _writer.Dispose();
            _writer = null;
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (_writer == null) return;
            FrameTimingManager.CaptureFrameTimings();
            WriteSample(Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime * 1000.0);
            if (++_framesSinceFlush >= FlushEveryFrames)
            {
                _framesSinceFlush = 0;
                _writer.Flush(); // keep data if the player crashes or the machine throttles hard
            }
        }

        private void WriteSample(double now, double frameMs)
        {
            var s = PerfSample.Create(now, frameMs);
            // Frame timing stats must be enabled in Player Settings; otherwise CPU/GPU stay empty (NaN).
            if (FrameTimingManager.GetLatestTimings(1, _timings) == 1)
            {
                s.CpuMs = _timings[0].cpuFrameTime > 0 ? _timings[0].cpuFrameTime : double.NaN;
                s.GpuMs = _timings[0].gpuFrameTime > 0 ? _timings[0].gpuFrameTime : double.NaN;
            }
            s.AllocatedMb = Profiler.GetTotalAllocatedMemoryLong() / BytesPerMb;
            s.ReservedMb = Profiler.GetTotalReservedMemoryLong() / BytesPerMb;
            s.GcMb = Profiler.GetMonoUsedSizeLong() / BytesPerMb;
            s.Scene = SceneManager.GetActiveScene().name;
            _live.Add(frameMs);
            _writer.Write(s);
            SampleRecorded?.Invoke(s);
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _writer?.Mark("error:" + type + ":" + Truncate(condition, 160));
        }

        private void OnApplicationQuit()
        {
            if (_writer != null)
            {
                _writer.Mark("application_quit");
                StopRecording();
            }
        }

        private void OnDestroy()
        {
            if (_writer != null)
            {
                if (_logErrors) Application.logMessageReceived -= OnLog;
                _writer.Dispose();
                _writer = null;
            }
        }

        private static string Truncate(string s, int max) =>
            string.IsNullOrEmpty(s) ? string.Empty : (s.Length <= max ? s : s.Substring(0, max));

        private static Dictionary<string, string> BuildMetadata(IReadOnlyDictionary<string, string> extra)
        {
            var meta = new Dictionary<string, string>
            {
                ["started_utc"] = DateTime.UtcNow.ToString("o"),
                ["unity_version"] = Application.unityVersion,
                ["app_version"] = Application.version,
                ["platform"] = Application.platform.ToString(),
                ["development_build"] = Debug.isDebugBuild.ToString(),
                ["device_model"] = SystemInfo.deviceModel,
                ["cpu"] = SystemInfo.processorType,
                ["cpu_cores"] = SystemInfo.processorCount.ToString(),
                ["gpu"] = SystemInfo.graphicsDeviceName,
                ["graphics_api"] = SystemInfo.graphicsDeviceType.ToString(),
                ["system_memory_mb"] = SystemInfo.systemMemorySize.ToString(),
                ["gpu_memory_mb"] = SystemInfo.graphicsMemorySize.ToString(),
                ["os"] = SystemInfo.operatingSystem,
                ["screen"] = $"{Screen.width}x{Screen.height}@{Screen.currentResolution.refreshRateRatio.value:0.##}",
                ["vsync"] = QualitySettings.vSyncCount.ToString(),
                ["target_frame_rate"] = Application.targetFrameRate.ToString(),
                ["quality_level"] = QualitySettings.names.Length > 0 ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "",
            };
            if (extra != null)
                foreach (var kv in extra) meta[kv.Key] = kv.Value;
            return meta;
        }
    }
}
