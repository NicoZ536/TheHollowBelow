// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Long-run (soak) test plan and state machine. Pure C#: the Unity side only forwards
// frames and performs the scene loads that this class requests.
using System;
using System.Collections.Generic;

namespace HollowBelow.QA.Perf
{
    /// <summary>Immutable description of a soak run.</summary>
    public sealed class SoakPlan
    {
        /// <summary>The official long-run tiers. Other durations are allowed for smoke runs but are never reported as a tier.</summary>
        public static readonly IReadOnlyList<int> OfficialTiersMinutes = new[] { 10, 20, 30 };

        public SoakPlan(double durationMinutes, IReadOnlyList<string> scenarios, double segmentSeconds = 120.0,
            double loadTimeoutSeconds = 60.0)
        {
            if (!(durationMinutes > 0) || double.IsInfinity(durationMinutes))
                throw new ArgumentOutOfRangeException(nameof(durationMinutes), "duration must be > 0");
            if (scenarios == null || scenarios.Count == 0)
                throw new ArgumentException("at least one scenario is required", nameof(scenarios));
            foreach (var s in scenarios)
                if (string.IsNullOrWhiteSpace(s)) throw new ArgumentException("scenario ids must not be empty", nameof(scenarios));
            if (!(segmentSeconds >= 10)) throw new ArgumentOutOfRangeException(nameof(segmentSeconds), "segment must be >= 10 s");
            if (!(loadTimeoutSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(loadTimeoutSeconds));
            DurationSeconds = durationMinutes * 60.0;
            Scenarios = new List<string>(scenarios).AsReadOnly();
            SegmentSeconds = segmentSeconds;
            LoadTimeoutSeconds = loadTimeoutSeconds;
            int rounded = (int)Math.Round(durationMinutes);
            OfficialTier = Math.Abs(durationMinutes - rounded) < 1e-9 && ((IList<int>)OfficialTiersMinutes).Contains(rounded)
                ? rounded : (int?)null;
        }

        public double DurationSeconds { get; }
        public IReadOnlyList<string> Scenarios { get; }
        public double SegmentSeconds { get; }
        public double LoadTimeoutSeconds { get; }

        /// <summary>10, 20 or 30 when the plan is an official long-run tier, otherwise null (smoke run).</summary>
        public int? OfficialTier { get; }

        /// <summary>Scenario for the n-th segment (round robin).</summary>
        public string ScenarioForSegment(int index) => Scenarios[((index % Scenarios.Count) + Scenarios.Count) % Scenarios.Count];
    }

    public enum SoakState
    {
        NotStarted,
        Loading,
        Running,
        Completed,
        Aborted,
    }

    /// <summary>Unity-side adapter: performs the scene load for a scenario id and later reports completion.</summary>
    public interface ISoakDriver
    {
        void RequestLoad(string scenarioId);
    }

    /// <summary>
    /// Drives a soak run: rotates scenarios every <see cref="SoakPlan.SegmentSeconds"/> (each rotation is a real
    /// level change, so load times and load-related leaks are measured too), writes load/error markers and
    /// stops after the planned duration. Time spent loading counts towards the duration.
    /// </summary>
    public sealed class SoakSession
    {
        private readonly SoakPlan _plan;
        private readonly ISoakDriver _driver;
        private readonly Action<string> _mark;
        private double _startTime;
        private double _segmentStart;
        private double _loadStart;
        private int _segment;
        private string _loadingScenario;

        public SoakSession(SoakPlan plan, ISoakDriver driver, Action<string> mark)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _driver = driver ?? throw new ArgumentNullException(nameof(driver));
            _mark = mark ?? throw new ArgumentNullException(nameof(mark));
        }

        public SoakState State { get; private set; } = SoakState.NotStarted;
        public string CurrentScenario { get; private set; }
        public int CompletedLoads { get; private set; }
        public int FailedLoads { get; private set; }
        public double ElapsedSeconds { get; private set; }
        public string AbortReason { get; private set; }
        public bool IsFinished => State == SoakState.Completed || State == SoakState.Aborted;

        public void Start(double now)
        {
            if (State != SoakState.NotStarted) throw new InvalidOperationException("soak session already started");
            _startTime = now;
            string tier = _plan.OfficialTier.HasValue ? _plan.OfficialTier.Value.ToString() : "custom";
            _mark($"soak_begin:tier={tier}:minutes={_plan.DurationSeconds / 60.0:0.##}");
            BeginLoad(now, _plan.ScenarioForSegment(0));
        }

        /// <summary>Call once per frame with the current real time in seconds.</summary>
        public void Tick(double now)
        {
            if (State == SoakState.NotStarted || IsFinished) return;
            ElapsedSeconds = now - _startTime;
            if (ElapsedSeconds >= _plan.DurationSeconds)
            {
                if (State == SoakState.Loading) _mark($"error:soak_ended_during_load:{_loadingScenario}");
                _mark("soak_end");
                State = SoakState.Completed;
                return;
            }
            if (State == SoakState.Loading)
            {
                if (now - _loadStart > _plan.LoadTimeoutSeconds)
                {
                    FailedLoads++;
                    _mark($"error:load_timeout:{_loadingScenario}");
                    _mark($"load_end:{_loadingScenario}");
                    Abort(now, $"load of '{_loadingScenario}' exceeded {_plan.LoadTimeoutSeconds:0.#} s");
                }
                return;
            }
            if (now - _segmentStart >= _plan.SegmentSeconds)
            {
                _segment++;
                BeginLoad(now, _plan.ScenarioForSegment(_segment));
            }
        }

        /// <summary>Reports the result of the load requested via <see cref="ISoakDriver.RequestLoad"/>.</summary>
        public void NotifyLoadCompleted(double now, string scenarioId, bool success, string error = null)
        {
            if (State != SoakState.Loading || !string.Equals(scenarioId, _loadingScenario, StringComparison.Ordinal))
            {
                _mark($"error:unexpected_load_completion:{scenarioId}");
                return;
            }
            _mark($"load_end:{scenarioId}");
            if (!success)
            {
                FailedLoads++;
                _mark($"error:load_failed:{scenarioId}:{error ?? "unknown"}");
                Abort(now, $"load of '{scenarioId}' failed: {error ?? "unknown"}");
                return;
            }
            CompletedLoads++;
            CurrentScenario = scenarioId;
            _loadingScenario = null;
            _segmentStart = now;
            State = SoakState.Running;
        }

        /// <summary>Ends the run early (e.g. exception, user quit). The log then cannot pass its tier.</summary>
        public void Abort(double now, string reason)
        {
            if (IsFinished) return;
            ElapsedSeconds = now - _startTime;
            AbortReason = string.IsNullOrWhiteSpace(reason) ? "aborted" : reason;
            _mark($"error:soak_aborted:{AbortReason}");
            State = SoakState.Aborted;
        }

        private void BeginLoad(double now, string scenario)
        {
            _loadingScenario = scenario;
            _loadStart = now;
            State = SoakState.Loading;
            _mark($"load_begin:{scenario}");
            try
            {
                _driver.RequestLoad(scenario);
            }
            catch (Exception ex)
            {
                NotifyLoadCompleted(now, scenario, false, ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
