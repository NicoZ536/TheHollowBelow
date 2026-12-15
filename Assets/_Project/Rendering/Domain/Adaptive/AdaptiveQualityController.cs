using System;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>One frame of timing data. Unknown values are <see cref="double.NaN"/>.</summary>
    public struct FrameSample
    {
        /// <summary>Unscaled real time in seconds at the end of the frame.</summary>
        public double Time;
        /// <summary>Wall-clock frame time (includes vSync waiting).</summary>
        public double FrameMs;
        /// <summary>CPU work time of the main thread (excluding vSync / present waits).</summary>
        public double CpuMs;
        /// <summary>GPU work time of the frame.</summary>
        public double GpuMs;

        public FrameSample(double time, double frameMs, double cpuMs, double gpuMs)
        {
            Time = time;
            FrameMs = frameMs;
            CpuMs = cpuMs;
            GpuMs = gpuMs;
        }

        public bool HasGpu => !double.IsNaN(GpuMs) && GpuMs > 0;
        public bool HasCpu => !double.IsNaN(CpuMs) && CpuMs > 0;
    }

    /// <summary>Tuning of the adaptive controller. Defaults are deliberately conservative to avoid visible flicker.</summary>
    [Serializable]
    public sealed class AdaptiveConfig
    {
        /// <summary>How often a decision is evaluated.</summary>
        public double evaluationIntervalSeconds = 0.5;
        /// <summary>Length of the sliding measurement window.</summary>
        public double windowSeconds = 2.0;
        /// <summary>Percentile of the work time compared with the budget (0.9 = ignore the slowest 10 %).</summary>
        public double percentile = 0.9;
        /// <summary>Degrade when the percentile exceeds budget × this factor.</summary>
        public double degradeAboveBudget = 0.95;
        /// <summary>Only consider upgrading below budget × this factor.</summary>
        public double upgradeBelowBudget = 0.78;
        /// <summary>The overload condition must hold this long before degrading.</summary>
        public double degradeSustainSeconds = 1.0;
        /// <summary>The headroom condition must hold this long before upgrading.</summary>
        public double upgradeSustainSeconds = 4.0;
        /// <summary>Minimum time between two degradations.</summary>
        public double minSecondsBetweenDegrades = 1.0;
        /// <summary>Minimum time after any change before an upgrade is allowed.</summary>
        public double minHoldBeforeUpgradeSeconds = 6.0;
        /// <summary>Above budget × this factor the controller drops two levels at once.</summary>
        public double severeOverloadFactor = 1.35;
        /// <summary>Frames slower than budget × this factor are treated as hitches (loading, shader compilation) and excluded.</summary>
        public double hitchFactor = 3.0;
        /// <summary>More consecutive "hitches" than this are sustained overload and are evaluated normally.</summary>
        public int maxConsecutiveHitches = 8;
        /// <summary>Time after a change before its effect is measured.</summary>
        public double settleSeconds = 0.75;
        /// <summary>An upgrade followed by a degrade within this time counts as oscillation.</summary>
        public double oscillationWindowSeconds = 12.0;
        /// <summary>Upper bound of the exponential upgrade back-off.</summary>
        public double maxUpgradeBackoffSeconds = 120.0;
        /// <summary>Back-off resets after this long without any degradation.</summary>
        public double backoffResetSeconds = 90.0;
        /// <summary>Safety margin applied to predicted upgrade cost.</summary>
        public double upgradeCostSafety = 1.2;
        /// <summary>Without GPU timings, probe one upgrade after this long at stable frame rate.</summary>
        public double probeIntervalSecondsWithoutGpuTiming = 20.0;
        /// <summary>Minimum number of samples in the window before any decision.</summary>
        public int minSamples = 20;
        /// <summary>Over budget for this long at the lowest level (or CPU-bound) ⇒ <see cref="AdaptiveQualityController.TargetUnreachable"/>.</summary>
        public double unreachableSustainSeconds = 3.0;

        public AdaptiveConfig Clone() => (AdaptiveConfig)MemberwiseClone();
    }

    /// <summary>
    /// Frame-rate stabiliser. Moves along a <see cref="QualityLadder"/> using:
    /// <list type="bullet">
    /// <item>sliding-window percentiles instead of single frames,</item>
    /// <item>hysteresis (separate degrade / upgrade thresholds),</item>
    /// <item>sustain times and minimum hold times,</item>
    /// <item>learned per-step costs so an upgrade is only attempted if it will fit,</item>
    /// <item>exponential back-off when an upgrade had to be reverted (anti-oscillation),</item>
    /// <item>CPU-bound detection – GPU quality is not sacrificed when the CPU is the bottleneck.</item>
    /// </list>
    /// Engine-independent and deterministic for a given sample sequence (unit-tested).
    /// </summary>
    public sealed class AdaptiveQualityController
    {
        readonly AdaptiveConfig m_Config;
        QualityLadder m_Ladder;
        double m_BudgetMs;

        readonly RollingWindow m_Gpu = new RollingWindow(1024);
        readonly RollingWindow m_Cpu = new RollingWindow(1024);
        readonly RollingWindow m_Frame = new RollingWindow(1024);

        double[] m_LearnedSavingMs;     // measured saving of step i (level i -> i+1), NaN if unknown
        int m_Level;
        double m_LastEvaluation = double.NegativeInfinity;
        double m_LastChangeTime = double.NegativeInfinity;
        double m_LastDegradeTime = double.NegativeInfinity;
        double m_LastUpgradeTime = double.NegativeInfinity;
        double m_OverSince = double.NaN;
        double m_HeadroomSince = double.NaN;
        double m_UpgradeBackoffSeconds;
        double m_StableSince;
        double m_UnreachableSince = double.NaN;
        int m_ConsecutiveHitches;
        bool m_Enabled = true;

        // Pending measurement of the step just taken.
        int m_PendingStep = -1;
        double m_PendingBeforeMs;
        double m_PendingTime;

        public AdaptiveQualityController(QualityLadder ladder, double frameBudgetMs, AdaptiveConfig config = null)
        {
            m_Config = config ?? new AdaptiveConfig();
            Reset(ladder, frameBudgetMs);
        }

        // ------------------------------------------------------------------ state

        public AdaptiveConfig Config => m_Config;
        public QualityLadder Ladder => m_Ladder;
        public int Level => m_Level;
        public double BudgetMs => m_BudgetMs;
        public PerformanceBound Bound { get; private set; }
        public string LastDecision { get; private set; } = "init";
        public int ChangeCount { get; private set; }
        public double CurrentGpuPercentileMs { get; private set; } = double.NaN;
        public double CurrentCpuPercentileMs { get; private set; } = double.NaN;
        public double CurrentFramePercentileMs { get; private set; } = double.NaN;
        public double UpgradeBackoffSeconds => m_UpgradeBackoffSeconds;
        public bool HasGpuTiming { get; private set; }

        /// <summary>
        /// Honest signal for the UI (issue #57): the frame budget is exceeded although the controller cannot help –
        /// either every quality step is already applied, or the CPU is the bottleneck. Cleared as soon as the budget
        /// is met again.
        /// </summary>
        public bool TargetUnreachable { get; private set; }

        /// <summary>Human-readable reason while <see cref="TargetUnreachable"/> is true, otherwise empty.</summary>
        public string TargetUnreachableReason { get; private set; } = string.Empty;

        /// <summary>Raised with the new level whenever the level changes.</summary>
        public event Action<int, string> LevelChanged;

        /// <summary>Raised when <see cref="TargetUnreachable"/> changes (value, reason).</summary>
        public event Action<bool, string> TargetUnreachableChanged;

        public GraphicsSettingsData CurrentSettings => m_Ladder.SettingsAt(m_Level);

        /// <summary>When disabled the controller returns to (and stays at) the baseline level.</summary>
        public bool Enabled
        {
            get => m_Enabled;
            set
            {
                if (m_Enabled == value) return;
                m_Enabled = value;
                ClearWindows();
                if (!value) SetLevel(m_Ladder.BaselineLevel, double.NaN, "adaptive disabled -> baseline", false);
            }
        }

        public void Reset(QualityLadder ladder, double frameBudgetMs)
        {
            if (ladder == null) throw new ArgumentNullException(nameof(ladder));
            if (frameBudgetMs <= 0) throw new ArgumentOutOfRangeException(nameof(frameBudgetMs));
            m_Ladder = ladder;
            m_BudgetMs = frameBudgetMs;
            m_LearnedSavingMs = new double[Math.Max(0, ladder.LevelCount - 1)];
            for (int i = 0; i < m_LearnedSavingMs.Length; i++) m_LearnedSavingMs[i] = double.NaN;
            m_Level = ladder.BaselineLevel;
            m_UpgradeBackoffSeconds = m_Config.minHoldBeforeUpgradeSeconds;
            m_LastChangeTime = m_LastDegradeTime = m_LastUpgradeTime = m_LastEvaluation = double.NegativeInfinity;
            m_StableSince = double.NaN;
            m_PendingStep = -1;
            ChangeCount = 0;
            LastDecision = "reset";
            ClearWindows();
        }

        /// <summary>Discards collected samples (call after loading screens, teleports, pause menus).</summary>
        public void ClearWindows()
        {
            m_Gpu.Clear();
            m_Cpu.Clear();
            m_Frame.Clear();
            m_OverSince = double.NaN;
            m_HeadroomSince = double.NaN;
            m_UnreachableSince = double.NaN;
            m_PendingStep = -1;
        }

        /// <summary>Learned saving of the step from <paramref name="level"/> to <paramref name="level"/>+1 in ms, NaN if unknown.</summary>
        public double LearnedSavingMs(int level) =>
            level >= 0 && level < m_LearnedSavingMs.Length ? m_LearnedSavingMs[level] : double.NaN;

        // ------------------------------------------------------------------ update

        /// <summary>Feeds one frame. Returns true when the level changed during this call.</summary>
        public bool AddSample(FrameSample sample)
        {
            if (!m_Enabled) return false;
            if (double.IsNaN(sample.FrameMs) || sample.FrameMs <= 0) return false;

            // Isolated very long frames (loading, shader/PSO compilation) are not representative and are skipped.
            // A *run* of them is sustained overload, not hitches – it must reach the controller, otherwise a
            // massively overloaded device would never be helped.
            double hitch = m_BudgetMs * m_Config.hitchFactor;
            if (sample.FrameMs > hitch)
            {
                m_ConsecutiveHitches++;
                if (m_ConsecutiveHitches <= m_Config.maxConsecutiveHitches) return false;
            }
            else
            {
                m_ConsecutiveHitches = 0;
            }

            m_Frame.Add(sample.Time, sample.FrameMs);
            if (sample.HasGpu) m_Gpu.Add(sample.Time, sample.GpuMs);
            if (sample.HasCpu) m_Cpu.Add(sample.Time, sample.CpuMs);

            if (sample.Time - m_LastEvaluation < m_Config.evaluationIntervalSeconds) return false;
            m_LastEvaluation = sample.Time;
            return Evaluate(sample.Time);
        }

        bool Evaluate(double now)
        {
            m_Frame.Trim(now, m_Config.windowSeconds);
            m_Gpu.Trim(now, m_Config.windowSeconds);
            m_Cpu.Trim(now, m_Config.windowSeconds);
            // Enough data: the usual sample count, or – at very low frame rates – a nearly full window.
            bool lowFrameRateWindow = m_Frame.Count >= 5 && m_Frame.SpanSeconds >= m_Config.windowSeconds * 0.75;
            if (m_Frame.Count < m_Config.minSamples && !lowFrameRateWindow) return false;
            int required = lowFrameRateWindow ? Math.Min(m_Config.minSamples / 2, m_Frame.Count / 2) : m_Config.minSamples / 2;

            HasGpuTiming = m_Gpu.Count >= required && m_Gpu.Count > 0;
            double frameP = m_Frame.Percentile(m_Config.percentile);
            double gpuP = HasGpuTiming ? m_Gpu.Percentile(m_Config.percentile) : double.NaN;
            double cpuP = m_Cpu.Count >= required && m_Cpu.Count > 0 ? m_Cpu.Percentile(m_Config.percentile) : double.NaN;
            CurrentFramePercentileMs = frameP;
            CurrentGpuPercentileMs = gpuP;
            CurrentCpuPercentileMs = cpuP;

            // Bottleneck classification.
            if (HasGpuTiming && !double.IsNaN(cpuP))
                Bound = gpuP > cpuP * 1.1 ? PerformanceBound.Gpu : cpuP > gpuP * 1.1 ? PerformanceBound.Cpu : PerformanceBound.Balanced;
            else
                Bound = PerformanceBound.Unknown;

            // The metric that GPU-side quality reductions influence.
            double metric = HasGpuTiming ? gpuP : frameP;
            bool cpuLimited = !double.IsNaN(cpuP) && cpuP > m_BudgetMs * m_Config.degradeAboveBudget && Bound == PerformanceBound.Cpu;

            ResolvePendingMeasurement(now, metric);

            if (double.IsNaN(m_StableSince)) m_StableSince = now;
            if (now - m_LastDegradeTime > m_Config.backoffResetSeconds && m_UpgradeBackoffSeconds > m_Config.minHoldBeforeUpgradeSeconds)
                m_UpgradeBackoffSeconds = m_Config.minHoldBeforeUpgradeSeconds;

            // Without GPU timing and with vSync, the frame time is quantised to the refresh interval:
            // "over budget" means we missed vblanks.
            double degradeThreshold = m_BudgetMs * (HasGpuTiming ? m_Config.degradeAboveBudget : 1.08);

            // ---------------------------------------------------------- CPU-bound
            // Lowering GPU quality cannot fix a CPU bottleneck: keep the image, report honestly.
            if (cpuLimited)
            {
                m_HeadroomSince = double.NaN;
                m_OverSince = double.NaN;
                LastDecision = "CPU-bound: GPU quality kept";
                UpdateUnreachable(now, true, "CPU-bound");
                return false;
            }

            // ---------------------------------------------------------- degrade
            if (metric > degradeThreshold)
            {
                m_HeadroomSince = double.NaN;
                if (double.IsNaN(m_OverSince)) m_OverSince = now;

                bool sustained = now - m_OverSince >= m_Config.degradeSustainSeconds;
                bool spaced = now - m_LastDegradeTime >= m_Config.minSecondsBetweenDegrades;
                bool settled = now - m_LastChangeTime >= m_Config.settleSeconds;
                if (sustained && spaced && settled && m_Level < m_Ladder.MaxLevel)
                {
                    int steps = metric > m_BudgetMs * m_Config.severeOverloadFactor ? 2 : 1;
                    int target = Math.Min(m_Ladder.MaxLevel, m_Level + steps);
                    // Oscillation: we upgraded recently and immediately have to come back down.
                    if (now - m_LastUpgradeTime < m_Config.oscillationWindowSeconds)
                    {
                        m_UpgradeBackoffSeconds = Math.Min(m_Config.maxUpgradeBackoffSeconds, Math.Max(m_UpgradeBackoffSeconds, m_Config.minHoldBeforeUpgradeSeconds) * 2);
                    }
                    SetLevel(target, metric, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "degrade {0}->{1}: p{2:0}={3:F2}ms > {4:F2}ms", m_Level, target, m_Config.percentile * 100, metric, degradeThreshold), true);
                    m_LastDegradeTime = now;
                    m_OverSince = now; // require a new sustain period before the next step
                    m_StableSince = now;
                    return true;
                }
                if (m_Level >= m_Ladder.MaxLevel)
                {
                    LastDecision = "over budget at lowest level";
                    UpdateUnreachable(now, true, "lowest quality level reached");
                }
                return false;
            }
            m_OverSince = double.NaN;
            UpdateUnreachable(now, false, null);

            // ---------------------------------------------------------- upgrade
            if (m_Level == 0) { LastDecision = "at best level"; return false; }

            bool cpuHasRoom = double.IsNaN(cpuP) || cpuP < m_BudgetMs * m_Config.degradeAboveBudget;
            if (HasGpuTiming)
            {
                if (metric < m_BudgetMs * m_Config.upgradeBelowBudget && cpuHasRoom)
                {
                    if (double.IsNaN(m_HeadroomSince)) m_HeadroomSince = now;
                    double predictedCost = PredictCostOfUndo(m_Level - 1, metric);
                    bool fits = metric + predictedCost * m_Config.upgradeCostSafety <= degradeThreshold * 0.97;
                    bool sustained = now - m_HeadroomSince >= m_Config.upgradeSustainSeconds;
                    bool held = now - m_LastChangeTime >= m_UpgradeBackoffSeconds;
                    if (!fits) { LastDecision = "headroom too small for next step"; return false; }
                    if (sustained && held)
                    {
                        int target = m_Level - 1;
                        SetLevel(target, metric, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "upgrade {0}->{1}: p{2:0}={3:F2}ms, predicted +{4:F2}ms", m_Level, target, m_Config.percentile * 100, metric, predictedCost), false);
                        m_LastUpgradeTime = now;
                        m_HeadroomSince = double.NaN;
                        return true;
                    }
                }
                else
                {
                    m_HeadroomSince = double.NaN;
                }
                LastDecision = "holding";
                return false;
            }

            // No GPU timing: slow, cautious probing.
            if (double.IsNaN(m_HeadroomSince)) m_HeadroomSince = now;
            double probeWait = Math.Max(m_Config.probeIntervalSecondsWithoutGpuTiming, m_UpgradeBackoffSeconds);
            if (now - m_HeadroomSince >= probeWait && now - m_LastChangeTime >= probeWait && cpuHasRoom)
            {
                int target = m_Level - 1;
                SetLevel(target, metric, "probe upgrade (no GPU timing) " + m_Level + "->" + target, false);
                m_LastUpgradeTime = now;
                m_HeadroomSince = double.NaN;
                return true;
            }
            LastDecision = "holding (no GPU timing)";
            return false;
        }

        void UpdateUnreachable(double now, bool over, string cause)
        {
            if (!over)
            {
                m_UnreachableSince = double.NaN;
                if (TargetUnreachable)
                {
                    TargetUnreachable = false;
                    TargetUnreachableReason = string.Empty;
                    TargetUnreachableChanged?.Invoke(false, string.Empty);
                }
                return;
            }
            if (double.IsNaN(m_UnreachableSince)) m_UnreachableSince = now;
            if (TargetUnreachable || now - m_UnreachableSince < m_Config.unreachableSustainSeconds) return;
            TargetUnreachable = true;
            // Built only on the state change, so steady-state ticks do not allocate.
            TargetUnreachableReason = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}: p{1:0} GPU {2:F1} ms, CPU {3:F1} ms, frame {4:F1} ms vs budget {5:F1} ms",
                cause, m_Config.percentile * 100, CurrentGpuPercentileMs, CurrentCpuPercentileMs, CurrentFramePercentileMs, m_BudgetMs);
            TargetUnreachableChanged?.Invoke(true, TargetUnreachableReason);
        }

        double PredictCostOfUndo(int stepIndex, double currentMetric)
        {
            double learned = LearnedSavingMs(stepIndex);
            if (!double.IsNaN(learned)) return learned;
            // Heuristic: a step that saves fraction f of the higher-quality cost C costs C*f, current = C*(1-f).
            double f = m_Ladder.Steps[stepIndex].EstimatedRelativeSaving;
            if (f >= 0.95) f = 0.95;
            return currentMetric * f / (1 - f);
        }

        void ResolvePendingMeasurement(double now, double metric)
        {
            if (m_PendingStep < 0) return;
            if (now - m_PendingTime < m_Config.settleSeconds + m_Config.windowSeconds * 0.5) return;
            double saving = m_PendingBeforeMs - metric;
            if (saving < 0) saving = 0;
            double old = m_LearnedSavingMs[m_PendingStep];
            m_LearnedSavingMs[m_PendingStep] = double.IsNaN(old) ? saving : old * 0.5 + saving * 0.5;
            m_PendingStep = -1;
        }

        void SetLevel(int target, double metricBefore, string reason, bool isDegrade)
        {
            target = Math.Max(0, Math.Min(m_Ladder.MaxLevel, target));
            if (target == m_Level) { LastDecision = reason; return; }

            // Learn only from single-step degrades (multi-step savings cannot be attributed).
            if (isDegrade && target == m_Level + 1 && !double.IsNaN(metricBefore))
            {
                m_PendingStep = m_Level;
                m_PendingBeforeMs = metricBefore;
                m_PendingTime = m_LastEvaluation;
            }
            else
            {
                m_PendingStep = -1;
            }

            m_Level = target;
            m_LastChangeTime = m_LastEvaluation;
            ChangeCount++;
            LastDecision = reason;
            // Samples taken with the old settings are no longer representative.
            m_Gpu.Clear();
            m_Cpu.Clear();
            m_Frame.Clear();
            LevelChanged?.Invoke(m_Level, reason);
        }
    }
}
