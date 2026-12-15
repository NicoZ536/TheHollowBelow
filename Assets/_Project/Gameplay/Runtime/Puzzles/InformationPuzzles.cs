using System;
using System.Collections.Generic;
using System.Text;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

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
            if (lockout > 0f && FailedAttempts % Mathf.Max(1, AttemptsBeforeLockout) == 0)
            {
                _lockout = lockout;
                return PuzzleFeedback.Rejected("alarm", "puzzle.hint.keypad_locked", ErrorNoiseRadius * 2f);
            }

            return PuzzleFeedback.Rejected("deny", "puzzle.hint.wrong_code", ErrorNoiseRadius);
        }

        public void Tick(float deltaTime) => _lockout = Mathf.Max(0f, _lockout - deltaTime);

        protected override void CaptureState(ISaveWriter writer) => writer.WriteInt("fails", FailedAttempts);

        protected override void RestoreState(ISaveReader reader)
        {
            FailedAttempts = Math.Max(0, reader.GetInt("fails", 0));
            _entry.Clear();
            _lockout = 0f;
        }
    }

    /// <summary>One selectable function of a research terminal.</summary>
    [Serializable]
    public sealed class TerminalEntry
    {
        public string Id = "entry";
        public string LabelKey = "terminal.entry";

        /// <summary>Minimum account clearance needed.</summary>
        public int RequiredClearance;

        /// <summary>Executing this entry solves the terminal puzzle.</summary>
        public bool IsObjective;

        /// <summary>Optional document/log revealed (added to the journal).</summary>
        public string RevealsDocumentId = string.Empty;

        /// <summary>Optional effects of this entry (unlock doors, power, flags).</summary>
        public PuzzleOutcome Effects = new PuzzleOutcome();

        /// <summary>Entries that can only run once (e.g. "release lockdown").</summary>
        public bool SingleUse = true;
    }

    [Serializable]
    public sealed class TerminalAccount
    {
        public string User = "user";
        public string Password = "password";
        public int Clearance;

        /// <summary>Knowledge id that tells the player these credentials (shown as hint when unlocked).</summary>
        public string CredentialKnowledgeId = string.Empty;
    }

    public enum TerminalScreen
    {
        Login = 0,
        Menu = 1,
        LockedOut = 2
    }

    /// <summary>
    /// Research computer: log in with credentials found in documents, then run functions limited by clearance.
    /// Credentials are case-insensitive for the user name, exact for the password.
    /// </summary>
    public sealed class TerminalPuzzle : PuzzleBase
    {
        private readonly TerminalAccount[] _accounts;
        private readonly TerminalEntry[] _entries;
        private readonly HashSet<string> _executed = new HashSet<string>(StringComparer.Ordinal);
        private readonly DocumentJournal _journal;
        private float _lockout;

        public TerminalPuzzle(string id, TerminalAccount[] accounts, TerminalEntry[] entries, DocumentJournal journal, PuzzleOutcome outcome)
            : base(id, outcome)
        {
            _accounts = accounts ?? Array.Empty<TerminalAccount>();
            _entries = entries ?? Array.Empty<TerminalEntry>();
            _journal = journal;
        }

        public TerminalScreen Screen => _lockout > 0f ? TerminalScreen.LockedOut : (CurrentClearance >= 0 ? TerminalScreen.Menu : TerminalScreen.Login);

        /// <summary>-1 while logged out.</summary>
        public int CurrentClearance { get; private set; } = -1;

        public string CurrentUser { get; private set; } = string.Empty;

        public int FailedLogins { get; private set; }

        public int MaxFailedLogins { get; set; } = 5;

        public float LockoutSeconds { get; set; } = 30f;

        public IReadOnlyList<TerminalEntry> Entries => _entries;

        public bool IsAvailable(TerminalEntry entry) =>
            entry != null && CurrentClearance >= entry.RequiredClearance && !(entry.SingleUse && _executed.Contains(entry.Id));

        public bool WasExecuted(string entryId) => _executed.Contains(entryId);

        public PuzzleFeedback Login(string user, string password)
        {
            if (_lockout > 0f)
            {
                return PuzzleFeedback.Rejected("error", "terminal.locked_out");
            }

            foreach (TerminalAccount account in _accounts)
            {
                if (string.Equals(account.User, user?.Trim(), StringComparison.OrdinalIgnoreCase) && account.Password == password)
                {
                    CurrentClearance = account.Clearance;
                    CurrentUser = account.User;
                    FailedLogins = 0;
                    return new PuzzleFeedback(true, "login");
                }
            }

            FailedLogins++;
            if (FailedLogins >= MaxFailedLogins)
            {
                FailedLogins = 0;
                _lockout = LockoutSeconds;
                return PuzzleFeedback.Rejected("alarm", "terminal.locked_out", 5f);
            }

            return PuzzleFeedback.Rejected("deny", "terminal.login_failed");
        }

        public void Logout()
        {
            CurrentClearance = -1;
            CurrentUser = string.Empty;
        }

        public PuzzleFeedback Execute(string entryId)
        {
            TerminalEntry entry = Array.Find(_entries, e => e.Id == entryId);
            if (entry == null || CurrentClearance < 0)
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (CurrentClearance < entry.RequiredClearance)
            {
                return PuzzleFeedback.Rejected("deny", "terminal.insufficient_clearance");
            }

            if (entry.SingleUse && _executed.Contains(entry.Id))
            {
                return PuzzleFeedback.Rejected("error", "terminal.already_done");
            }

            _executed.Add(entry.Id);
            Effects?.Apply(entry.Effects);
            if (!string.IsNullOrEmpty(entry.RevealsDocumentId))
            {
                _journal?.Collect(entry.RevealsDocumentId);
            }

            if (entry.IsObjective)
            {
                MarkSolved();
            }

            return new PuzzleFeedback(true, "confirm");
        }

        public void Tick(float deltaTime) => _lockout = Mathf.Max(0f, _lockout - deltaTime);

        protected override void CaptureState(ISaveWriter writer) => writer.WriteStringList("executed", new List<string>(_executed));

        protected override void RestoreState(ISaveReader reader)
        {
            _executed.Clear();
            if (reader.TryGetStringList("executed", out IReadOnlyList<string> ids))
            {
                foreach (string id in ids)
                {
                    _executed.Add(id);
                }
            }

            Logout();
            _lockout = 0f;
        }
    }

    public enum AudioFilterBand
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

        public AudioAnalysisPuzzle(string id, string recordingId, int targetSpeedIndex, AudioFilterBand targetBand, bool targetReversed, PuzzleOutcome outcome)
            : base(id, outcome)
        {
            RecordingId = recordingId ?? string.Empty;
            TargetSpeedIndex = Mathf.Clamp(targetSpeedIndex, 0, SpeedSteps.Length - 1);
            TargetBand = targetBand;
            TargetReversed = targetReversed;
            SpeedIndex = Array.IndexOf(SpeedSteps, 1f);
        }

        public string RecordingId { get; }

        public int TargetSpeedIndex { get; }

        public AudioFilterBand TargetBand { get; }

        public bool TargetReversed { get; }

        public int SpeedIndex { get; private set; }

        public float PlaybackSpeed => SpeedSteps[SpeedIndex];

        public AudioFilterBand Band { get; private set; }

        public bool Reversed { get; private set; }

        /// <summary>0 = noise only, 1 = hidden message fully intelligible.</summary>
        public float Clarity01
        {
            get
            {
                float speed = 1f - Mathf.Abs(SpeedIndex - TargetSpeedIndex) / (float)(SpeedSteps.Length - 1);
                float band = Band == TargetBand ? 1f : (Band == AudioFilterBand.None ? 0.3f : 0f);
                float direction = Reversed == TargetReversed ? 1f : 0f;
                return Mathf.Clamp01(speed * 0.4f + band * 0.35f + direction * 0.25f) * (Reversed == TargetReversed ? 1f : 0.5f);
            }
        }

        public bool IsExact => SpeedIndex == TargetSpeedIndex && Band == TargetBand && Reversed == TargetReversed;

        public void SetSpeedIndex(int index) => SpeedIndex = Mathf.Clamp(index, 0, SpeedSteps.Length - 1);

        public void SetBand(AudioFilterBand band) => Band = band;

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
            Band = Enum.IsDefined(typeof(AudioFilterBand), band) ? (AudioFilterBand)band : AudioFilterBand.None;
            Reversed = reader.GetBool("reversed", false);
        }
    }
}
