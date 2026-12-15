using System;
using System.Collections.Generic;
using System.Text;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Progression;

namespace HollowBelow.Gameplay.Puzzles
{
    /// <summary>
    /// Keypad lock. The code is assembled from documents (each fragment is a knowledge id the UI can show as a hint once
    /// unlocked). Every key press beeps (audible to creatures nearby); repeated failures lock the pad on hard difficulty.
    /// </summary>
    public sealed class CodeLockPuzzle : PuzzleBase
    {
        private readonly string _code;
        private readonly StringBuilder _entry = new StringBuilder(8);
        private readonly IDifficultyService _difficulty;
        private float _lockout;

        public CodeLockPuzzle(string id, string code, IReadOnlyList<string> fragmentKnowledgeIds, IDifficultyService difficulty, PuzzleOutcome outcome)
            : base(id, outcome)
        {
            if (string.IsNullOrEmpty(code))
            {
                throw new ArgumentException("Code must not be empty.", nameof(code));
            }

            foreach (char c in code)
            {
                if (c < '0' || c > '9')
                {
                    throw new ArgumentException("Keypad codes are digits only.", nameof(code));
                }
            }

            _code = code;
            FragmentKnowledgeIds = fragmentKnowledgeIds ?? Array.Empty<string>();
            _difficulty = difficulty;
        }

        public int CodeLength => _code.Length;

        public string Entry => _entry.ToString();

        public IReadOnlyList<string> FragmentKnowledgeIds { get; }

        public int FailedAttempts { get; private set; }

        public int AttemptsBeforeLockout { get; set; } = 3;

        public float KeyNoiseRadius { get; set; } = 3f;

        public float ErrorNoiseRadius { get; set; } = 6f;

        public bool IsLockedOut => _lockout > 0f;

        public float LockoutRemaining => _lockout;

        /// <summary>Number of fragments the player already knows (for the "you have 2/3 parts" hint).</summary>
        public int KnownFragments(IKnowledgeLog knowledge)
        {
            int n = 0;
            if (knowledge == null)
            {
                return 0;
            }

            foreach (string id in FragmentKnowledgeIds)
            {
                if (knowledge.IsUnlocked(id))
                {
                    n++;
                }
            }

            return n;
        }

        public PuzzleFeedback PressDigit(int digit)
        {
            if (IsSolved || IsLockedOut || digit < 0 || digit > 9)
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (_entry.Length >= _code.Length)
            {
                return PuzzleFeedback.Rejected("error");
            }

            _entry.Append((char)('0' + digit));
            return new PuzzleFeedback(true, "beep", KeyNoiseRadius);
        }

        public PuzzleFeedback Clear()
        {
            _entry.Clear();
            return new PuzzleFeedback(true, "beep", KeyNoiseRadius);
        }

        public PuzzleFeedback Submit()
        {
            if (IsSolved)
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (IsLockedOut)
            {
                return PuzzleFeedback.Rejected("error", "puzzle.hint.keypad_locked");
            }

            string entered = _entry.ToString();
            _entry.Clear();
            if (entered == _code)
            {
                MarkSolved();
                return new PuzzleFeedback(true, "accept", KeyNoiseRadius);
            }

            FailedAttempts++;
            float lockout = _difficulty?.Current.KeypadLockoutSeconds ?? 0f;
            if (lockout > 0f && FailedAttempts % MathX.Max(1, AttemptsBeforeLockout) == 0)
            {
                _lockout = lockout;
                return PuzzleFeedback.Rejected("alarm", "puzzle.hint.keypad_locked", ErrorNoiseRadius * 2f);
            }

            return PuzzleFeedback.Rejected("deny", "puzzle.hint.wrong_code", ErrorNoiseRadius);
        }

        public void Tick(float deltaTime) => _lockout = MathX.Max(0f, _lockout - deltaTime);

        protected override void CaptureState(ISaveWriter writer) => writer.WriteInt("fails", FailedAttempts);

        protected override void RestoreState(ISaveReader reader)
        {
            FailedAttempts = Math.Max(0, reader.GetInt("fails", 0));
            _entry.Clear();
            _lockout = 0f;
        }
    }

    /// <summary>Engine-free mirror of Contracts.Puzzles.AudioFilterBand (values checked by ContractParityTests).</summary>
    public enum AnalysisFilterBand
    {
        None = 0,
        LowPass = 1,
        BandPass = 2,
        HighPass = 3,
        Notch = 4
    }

    /// <summary>
    /// Analyze a damaged recording: choose playback speed, filter band and direction until the hidden voice is clear,
    /// then mark the segment. <see cref="Clarity01"/> drives the audio crossfade so the player hears progress.
    /// </summary>
    public sealed class AudioAnalysisPuzzle : PuzzleBase
    {
        public static readonly float[] SpeedSteps = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f };

        public AudioAnalysisPuzzle(string id, string recordingId, int targetSpeedIndex, AnalysisFilterBand targetBand, bool targetReversed, PuzzleOutcome outcome)
            : base(id, outcome)
        {
            RecordingId = recordingId ?? string.Empty;
            TargetSpeedIndex = MathX.Clamp(targetSpeedIndex, 0, SpeedSteps.Length - 1);
            TargetBand = targetBand;
            TargetReversed = targetReversed;
            SpeedIndex = Array.IndexOf(SpeedSteps, 1f);
        }

        public string RecordingId { get; }

        public int TargetSpeedIndex { get; }

        public AnalysisFilterBand TargetBand { get; }

        public bool TargetReversed { get; }

        public int SpeedIndex { get; private set; }

        public float PlaybackSpeed => SpeedSteps[SpeedIndex];

        public AnalysisFilterBand Band { get; private set; }

        public bool Reversed { get; private set; }

        /// <summary>0 = noise only, 1 = hidden message fully intelligible.</summary>
        public float Clarity01
        {
            get
            {
                float speed = 1f - MathX.Abs(SpeedIndex - TargetSpeedIndex) / (float)(SpeedSteps.Length - 1);
                float band = Band == TargetBand ? 1f : (Band == AnalysisFilterBand.None ? 0.3f : 0f);
                float direction = Reversed == TargetReversed ? 1f : 0f;
                return MathX.Clamp01(speed * 0.4f + band * 0.35f + direction * 0.25f) * (Reversed == TargetReversed ? 1f : 0.5f);
            }
        }

        public bool IsExact => SpeedIndex == TargetSpeedIndex && Band == TargetBand && Reversed == TargetReversed;

        public void SetSpeedIndex(int index) => SpeedIndex = MathX.Clamp(index, 0, SpeedSteps.Length - 1);

        public void SetBand(AnalysisFilterBand band) => Band = band;

        public void SetReversed(bool reversed) => Reversed = reversed;

        /// <summary>Player marks the current setting as "found it".</summary>
        public PuzzleFeedback Confirm()
        {
            if (IsSolved)
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (!IsExact)
            {
                return PuzzleFeedback.Rejected("static", "puzzle.hint.audio_unclear");
            }

            MarkSolved();
            return new PuzzleFeedback(true, "reveal");
        }

        protected override void CaptureState(ISaveWriter writer)
        {
            writer.WriteInt("speed", SpeedIndex);
            writer.WriteInt("band", (int)Band);
            writer.WriteBool("reversed", Reversed);
        }

        protected override void RestoreState(ISaveReader reader)
        {
            SetSpeedIndex(reader.GetInt("speed", SpeedIndex));
            int band = reader.GetInt("band", 0);
            Band = Enum.IsDefined(typeof(AnalysisFilterBand), band) ? (AnalysisFilterBand)band : AnalysisFilterBand.None;
            Reversed = reader.GetBool("reversed", false);
        }
    }
}
