// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Writes the THB-PERF v1 CSV format consumed by Tools/qa/perf_analyze.py.
// Spec: docs/qa/PERF_LOG_FORMAT.md
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HollowBelow.QA.Perf
{
    /// <summary>One frame sample. Optional values use NaN for "not available".</summary>
    public struct PerfSample
    {
        public double TimeSeconds;
        public double FrameMs;
        public double CpuMs;
        public double GpuMs;
        public double AllocatedMb;
        public double ReservedMb;
        public double GcMb;
        /// <summary>Managed bytes allocated during this frame (IPerformanceMonitor), NaN if unknown.</summary>
        public double GcAllocBytes;
        public string Scene;

        public static PerfSample Create(double timeSeconds, double frameMs) => new PerfSample
        {
            TimeSeconds = timeSeconds,
            FrameMs = frameMs,
            CpuMs = double.NaN,
            GpuMs = double.NaN,
            AllocatedMb = double.NaN,
            ReservedMb = double.NaN,
            GcMb = double.NaN,
            GcAllocBytes = double.NaN,
            Scene = string.Empty,
        };
    }

    public sealed class PerfLogWriter : IDisposable
    {
        public const string FormatTag = "THB-PERF v1";
        public const string Header = "t_s,frame_ms,cpu_ms,gpu_ms,alloc_mb,reserved_mb,gc_mb,gc_alloc_b,scene,marker";

        private readonly TextWriter _writer;
        private readonly bool _ownsWriter;
        private readonly List<string> _pendingMarkers = new List<string>();
        private readonly StringBuilder _line = new StringBuilder(160);
        private double _lastTime = double.NegativeInfinity;
        private bool _headerWritten;
        private bool _disposed;

        public PerfLogWriter(TextWriter writer, bool ownsWriter = true)
        {
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _ownsWriter = ownsWriter;
        }

        public long RowsWritten { get; private set; }
        public int DroppedSamples { get; private set; }

        /// <summary>Writes metadata and the column header. Must be called once before samples.</summary>
        public void WriteHeader(IReadOnlyDictionary<string, string> metadata)
        {
            ThrowIfDisposed();
            if (_headerWritten) throw new InvalidOperationException("header already written");
            _writer.Write("# ");
            _writer.WriteLine(FormatTag);
            if (metadata != null)
            {
                foreach (var kv in metadata)
                {
                    _writer.Write("# ");
                    _writer.Write(Clean(kv.Key).Replace("=", "_"));
                    _writer.Write('=');
                    _writer.WriteLine(Clean(kv.Value));
                }
            }
            _writer.WriteLine(Header);
            _headerWritten = true;
        }

        /// <summary>Queues a marker (e.g. "load_begin:Lab", "error:...") for the next written sample.</summary>
        public void Mark(string marker)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(marker)) return;
            _pendingMarkers.Add(Clean(marker).Replace("|", "/"));
        }

        public bool HasPendingMarkers => _pendingMarkers.Count > 0;

        /// <summary>Writes a sample. Samples with time going backwards or invalid frame time are dropped and counted.</summary>
        public bool Write(in PerfSample s)
        {
            ThrowIfDisposed();
            if (!_headerWritten) throw new InvalidOperationException("WriteHeader must be called first");
            if (double.IsNaN(s.TimeSeconds) || s.TimeSeconds < _lastTime || !(s.FrameMs > 0) || double.IsInfinity(s.FrameMs))
            {
                DroppedSamples++;
                return false;
            }
            _lastTime = s.TimeSeconds;
            _line.Clear();
            Num(s.TimeSeconds, "F4").Append(',');
            Num(s.FrameMs, "F3").Append(',');
            Num(s.CpuMs, "F3").Append(',');
            Num(s.GpuMs, "F3").Append(',');
            Num(s.AllocatedMb, "F2").Append(',');
            Num(s.ReservedMb, "F2").Append(',');
            Num(s.GcMb, "F2").Append(',');
            Num(s.GcAllocBytes, "F0").Append(',');
            _line.Append(Clean(s.Scene)).Append(',');
            for (int i = 0; i < _pendingMarkers.Count; i++)
            {
                if (i > 0) _line.Append('|');
                _line.Append(_pendingMarkers[i]);
            }
            _pendingMarkers.Clear();
            _writer.WriteLine(_line.ToString());
            RowsWritten++;
            return true;
        }

        public void Flush()
        {
            if (!_disposed) _writer.Flush();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _writer.Flush();
            if (_ownsWriter) _writer.Dispose();
            _disposed = true;
        }

        private StringBuilder Num(double v, string format)
        {
            if (!double.IsNaN(v) && !double.IsInfinity(v)) _line.Append(v.ToString(format, CultureInfo.InvariantCulture));
            return _line;
        }

        /// <summary>Removes characters that would break the CSV row (commas, newlines, '#').</summary>
        internal static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (c == ',' || c == ';') sb.Append(' ');
                else if (c == '\r' || c == '\n' || c == '\t') sb.Append(' ');
                else if (c == '#' && sb.Length == 0) sb.Append('_');
                else if (c == '"') sb.Append('\'');
                else sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(PerfLogWriter));
        }
    }
}
