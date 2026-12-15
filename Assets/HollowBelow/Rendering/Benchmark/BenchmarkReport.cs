using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using HollowBelow.Rendering.Core;
using UnityEngine;

namespace HollowBelow.Rendering.Benchmark
{
    public enum BenchmarkMode
    {
        /// <summary>Hardware-specific candidate list, stops at the first passing profile. ~2–4 min.</summary>
        Quick = 0,
        /// <summary>Every built-in profile, 3 warm runs each. ~10–15 min.</summary>
        Full = 1,
    }

    [Serializable]
    public sealed class BenchmarkOptions
    {
        public BenchmarkMode mode = BenchmarkMode.Quick;
        [Tooltip("Warm runs per profile (an additional cold run is always recorded).")]
        public int warmRuns = 2;
        [Tooltip("Length of one pass along the camera path (s).")]
        public float runSeconds = 30f;
        public float warmupSeconds = 2f;
        public float validationSeconds = 20f;
        [Tooltip("Optional soak test on the chosen profile with adaptive performance on (minutes, 0 = off). Indicative only.")]
        public float soakMinutes = 0f;
        public bool applyRecommendation = true;
        public bool showProgress = true;
        [Tooltip("Write report.json / report.md / frames.csv to persistentDataPath/Benchmarks.")]
        public bool writeFiles = true;
        public bool recordFrameCsv = true;
        /// <summary>Explicit profile list (overrides the hardware-specific candidate order).</summary>
        public List<GraphicsProfileId> profiles;

        public static BenchmarkOptions Quick() => new BenchmarkOptions();

        public static BenchmarkOptions Full() => new BenchmarkOptions { mode = BenchmarkMode.Full, warmRuns = 3 };
    }

    [Serializable]
    public sealed class SoakResult
    {
        public float minutes;
        public double firstMinuteWorkP95Ms;
        public double lastMinuteWorkP95Ms;
        public double driftRatio;
        public int adaptiveLevelChanges;
        public int finalAdaptiveLevel;
        public string note = "Indicative only: a soak of a few minutes does not reproduce long-term thermal saturation.";
    }

    [Serializable]
    public sealed class BenchmarkReport
    {
        public string timestampUtc;
        public string unityVersion;
        public string mode;
        public HardwareInfo hardware;
        public HardwareClass hardwareClass;
        public bool passivelyCooled;
        public bool gpuTimingAvailable;
        public bool weatheredLitAvailable;
        public List<BenchmarkRunResult> runs = new List<BenchmarkRunResult>();
        public List<ProfileSummary> summaries = new List<ProfileSummary>();
        public Recommendation recommendation;
        public List<ProfileSummary> validations = new List<ProfileSummary>();
        public string validationOutcome;
        public GraphicsProfileId finalProfile;
        public bool finalProfileValidated;
        public SoakResult soak;
        public List<string> notes = new List<string>();
        public string reportDirectory;
        public bool aborted;
    }

    /// <summary>One recorded frame (CSV export).</summary>
    public struct FrameRecord
    {
        public GraphicsProfileId profile;
        public int run;
        public bool validation;
        public int segment;
        public float time;
        public double frameMs, cpuMs, gpuMs;
    }

    static class BenchmarkReportWriter
    {
        public static string Write(BenchmarkReport report, List<FrameRecord> frames, bool writeCsv)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "Benchmarks", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(dir);
                report.reportDirectory = dir;
                File.WriteAllText(Path.Combine(dir, "report.json"), JsonUtility.ToJson(report, true));
                File.WriteAllText(Path.Combine(dir, "report.md"),
                    BenchmarkRecommender.FormatMarkdown(report.hardware, report.summaries, report.recommendation, report.validationOutcome) + Notes(report));
                if (writeCsv && frames != null)
                {
                    var sb = new StringBuilder(frames.Count * 48);
                    sb.AppendLine("profile,run,validation,segment,time_s,frame_ms,cpu_ms,gpu_ms");
                    foreach (var f in frames)
                    {
                        sb.Append(f.profile).Append(',').Append(f.run).Append(',').Append(f.validation ? 1 : 0).Append(',').Append(f.segment).Append(',')
                          .Append(f.time.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                          .Append(f.frameMs.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                          .Append(double.IsNaN(f.cpuMs) ? "" : f.cpuMs.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                          .Append(double.IsNaN(f.gpuMs) ? "" : f.gpuMs.ToString("F3", CultureInfo.InvariantCulture)).Append('\n');
                    }
                    File.WriteAllText(Path.Combine(dir, "frames.csv"), sb.ToString());
                }
                return dir;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HollowBelow.Benchmark] Could not write report files: " + e.Message);
                return null;
            }
        }

        static string Notes(BenchmarkReport r)
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("## Notes");
            sb.AppendLine("- Final profile: " + BuiltInProfiles.DisplayName(r.finalProfile) + (r.finalProfileValidated ? " (validated)" : " (NOT validated)"));
            sb.AppendLine("- GPU timing available: " + (r.gpuTimingAvailable ? "yes" : "no (frame time used; GPU load is estimated, not measured)"));
            sb.AppendLine("- Material path: " + (r.weatheredLitAvailable ? "HollowBelow/WeatheredLit" : "URP/Lit fallback (WeatheredLit shader not found)"));
            if (r.soak != null)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Soak {0:F0} min: p95 work {1:F2} -> {2:F2} ms ({3:+0.0%;-0.0%}), adaptive changes {4}. {5}",
                    r.soak.minutes, r.soak.firstMinuteWorkP95Ms, r.soak.lastMinuteWorkP95Ms, r.soak.driftRatio, r.soak.adaptiveLevelChanges, r.soak.note));
            foreach (var n in r.notes) sb.AppendLine("- " + n);
            return sb.ToString();
        }
    }
}
