using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Story.Domain;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Plays dialogue sequences (.hollow) as one <see cref="ITickable"/> (phase Update). Drives the engine-free
    /// <see cref="DialogueRunner"/> and turns its actions into VO, subtitles, events and choices.
    /// Priority rules (docs/systems/story.md):
    /// critical interrupts everything except another critical; high interrupts low/normal when the running sequence is
    /// interruptible; otherwise requests queue (max. 2 waiting per priority, low requests are dropped while something plays).
    /// Interrupted sequences are not resumed. Tick is allocation-free (layouts and VO ids are cached on first use).
    /// </summary>
    public sealed class SequencePlayer : ITickable, IInitializable, IDisposable
    {
        public const int MaxQueuedPerPriority = 2;
        public const int MaxActionsPerTick = 64;
        public const int TickOrder = 0;
        private const float VoStopFadeSeconds = 0.15f;
        private const float VoOverrunFactor = 3f;
        private const float VoOverrunSeconds = 10f;
        private const string InputLockReason = "story.sequence";

        /// <summary>A line can be skipped only after this time, so the Submit that started the scene does not skip line one.</summary>
        public const float MinSecondsBeforeSkip = 0.3f;

        private readonly IServiceRegistry _services;
        private readonly IEventBus _eventBus;
        private readonly List<PendingRequest> _queue = new List<PendingRequest>(8);
        private readonly List<PendingRequest> _deferred = new List<PendingRequest>(4);
        private readonly Dictionary<string, LineLayout> _layouts = new Dictionary<string, LineLayout>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _voCueIds = new Dictionary<string, string>(StringComparer.Ordinal);

        private StoryContentService _content;
        private StoryStateService _state;
        private ILocalizationService _localization;
        private IAudioCueService _audio;
        private IPlayerLocator _player;
        private IPlayerInputLock _inputLock;
        private IPaAnchorProvider _paAnchors;
        private IDisposable _tickRegistration;
        private DialogueRunner _runner;

        private bool _running;
        private bool _busy;
        private Mode _mode;
        private DialogueSequence _root;
        private StoryPriority _rootPriority;
        private Transform _anchor;
        private IDisposable _inputLockToken;
        private float _waitRemaining;

        // Current line
        private bool _lineActive;
        private string _lineId;
        private string _speakerName;
        private string _speakerColor;
        private LineLayout _layout;
        private int _pageIndex;
        private float _lineElapsed;
        private AudioHandle _voHandle;
        private bool _hasVo;

        // Current choice
        private ScriptCommand _choice;
        private int _choiceToken;
        private float _choiceElapsed;

        public SequencePlayer(IServiceRegistry services, IEventBus eventBus)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        private enum Mode
        {
            Idle,
            Advance,
            Line,
            Wait,
            Choice
        }

        public bool IsPlaying => _running;

        /// <summary>Id of the requested (root) sequence that is playing, null when idle.</summary>
        public string CurrentSequenceId => _running ? _root.Id : null;

        /// <summary>Sequence the runner is currently in (may differ from the root after GOTO/choices).</summary>
        public string CurrentInnerSequenceId => _running && _runner.CurrentSequence != null ? _runner.CurrentSequence.Id : null;

        public StoryPriority CurrentPriority => _rootPriority;

        /// <summary>True while a sequence with <c>@lock_input true</c> holds the player input lock (overlay offers Skip).</summary>
        public bool IsLockingInput => _running && _inputLockToken != null;

        /// <summary>True while a subtitle line is shown and can be skipped (<see cref="SkipLine"/>).</summary>
        public bool CanSkipLine => _running && _mode == Mode.Line && _lineActive && _lineElapsed >= MinSecondsBeforeSkip;

        public int QueuedCount => _queue.Count;

        public bool IsAwaitingChoice => _running && _mode == Mode.Choice;

        public int CurrentChoiceToken => IsAwaitingChoice ? _choiceToken : 0;

        /// <summary>Timeout of the pending choice in seconds (0 = none).</summary>
        public float ChoiceTimeoutSeconds => IsAwaitingChoice ? _choice.ChoiceTimeout : 0f;

        /// <summary>Seconds left until the pending choice falls back to its default (0 without timeout).</summary>
        public float ChoiceRemainingSeconds
        {
            get
            {
                if (!IsAwaitingChoice || _choice.ChoiceTimeout <= 0f)
                {
                    return 0f;
                }

                float remaining = _choice.ChoiceTimeout - _choiceElapsed;
                return remaining > 0f ? remaining : 0f;
            }
        }

        public void Initialize()
        {
            if (!_services.TryResolve(out _content))
            {
                Log.Error(StoryLog.Channel, "SequencePlayer: StoryContentService missing.");
                _content = new StoryContentService();
            }

            if (!_services.TryResolve(out _state))
            {
                Log.Error(StoryLog.Channel, "SequencePlayer: StoryStateService missing.");
            }

            _services.TryResolve(out _localization);
            _services.TryResolve(out _audio);
            _services.TryResolve(out _player);
            _services.TryResolve(out _inputLock);

            StoryState state = _state != null ? _state.State : new StoryState();
            _runner = new DialogueRunner(_content.Database.Library, state);
            _runner.SequenceEntered += OnSequenceEntered;

            if (_services.TryResolve(out ITickScheduler scheduler))
            {
                _tickRegistration = scheduler.Register(this, TickPhase.Update, TickOrder);
            }
            else
            {
                Log.Error(StoryLog.Channel, "SequencePlayer: ITickScheduler missing, sequences will not advance.");
            }
        }

        public void Dispose()
        {
            if (_running)
            {
                Finish(true);
            }

            _queue.Clear();
            _deferred.Clear();
            _tickRegistration?.Dispose();
            _tickRegistration = null;
            if (_runner != null)
            {
                _runner.SequenceEntered -= OnSequenceEntered;
            }
        }

        /// <summary>
        /// Requests a sequence. Returns true when it started, interrupted the current one or was queued (or is already
        /// playing/queued); false when unknown or dropped by the priority rules.
        /// </summary>
        /// <param name="anchor">Optional speaker/source transform: world/creature lines and SFX play attached to it.</param>
        public bool Request(string sequenceId, Transform anchor = null)
        {
            if (_runner == null)
            {
                Log.Error(StoryLog.Channel, "SequencePlayer used before Initialize.");
                return false;
            }

            if (!_content.TryGetSequence(sequenceId, out DialogueSequence sequence))
            {
                Log.Error(StoryLog.Channel, "Unknown sequence '" + sequenceId + "'.");
                return false;
            }

            var request = new PendingRequest(sequence, ParsePriority(sequence.Priority), anchor);
            if (_busy)
            {
                // Requested from inside an action (event handler): decide after the current step.
                _deferred.Add(request);
                return true;
            }

            return Decide(request);
        }

        /// <summary>True when the sequence is playing (as root) or waiting in the queue.</summary>
        public bool IsActiveOrQueued(string sequenceId)
        {
            if (sequenceId == null)
            {
                return false;
            }

            if (_running && string.Equals(_root.Id, sequenceId, StringComparison.Ordinal))
            {
                return true;
            }

            for (int i = 0; i < _queue.Count; i++)
            {
                if (string.Equals(_queue[i].Sequence.Id, sequenceId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            for (int i = 0; i < _deferred.Count; i++)
            {
                DialogueSequence deferred = _deferred[i].Sequence;
                if (deferred != null && string.Equals(deferred.Id, sequenceId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Stops the running sequence (published as interrupted). Queued sequences continue afterwards.</summary>
        public void StopCurrent()
        {
            if (_running)
            {
                Finish(true);
            }
        }

        /// <summary>Stops everything and clears the queue (new game, load, death).</summary>
        public void StopAll()
        {
            _queue.Clear();
            _deferred.Clear();
            StopCurrent();
        }

        /// <summary>Answers the pending choice. Ignored (false) for stale tokens or invalid indices.</summary>
        public bool Choose(int choiceToken, int optionIndex)
        {
            if (!IsAwaitingChoice || choiceToken != _choiceToken || optionIndex < 0 || optionIndex >= _choice.Options.Count)
            {
                return false;
            }

            string optionId = _choice.Options[optionIndex].Id;
            ResolveChoice(optionId, false);
            return true;
        }

        /// <summary>
        /// Ends the current line now (VO fades out, subtitle cleared) and continues with the next action. Waits, SFX and
        /// choices are not skipped: timed beats stay intact and decisions stay deliberate. Returns false if nothing was skipped.
        /// </summary>
        public bool SkipLine()
        {
            if (!CanSkipLine)
            {
                return false;
            }

            EndLine();
            _mode = Mode.Advance;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!_running)
            {
                ProcessDeferred();
                if (!_running)
                {
                    if (_queue.Count == 0)
                    {
                        return;
                    }

                    StartNextQueued();
                    if (!_running)
                    {
                        return;
                    }
                }
            }

            switch (_mode)
            {
                case Mode.Wait:
                    _waitRemaining -= deltaTime;
                    if (_waitRemaining <= 0f)
                    {
                        _mode = Mode.Advance;
                    }

                    break;
                case Mode.Line:
                    UpdateLine(deltaTime);
                    break;
                case Mode.Choice:
                    UpdateChoice(deltaTime);
                    break;
            }

            if (_running && _mode == Mode.Advance)
            {
                RunActions();
            }

            ProcessDeferred();
        }

        private bool Decide(in PendingRequest request)
        {
            if (IsActiveOrQueued(request.Sequence.Id))
            {
                return true;
            }

            if (!_running)
            {
                Start(request);
                return true;
            }

            if (ShouldInterrupt(request.Priority))
            {
                Log.Debug(StoryLog.Channel, "Sequence '" + request.Sequence.Id + "' interrupts '" + _root.Id + "'.");

                // Requests raised by StorySequenceEnded handlers must not start in between: defer them.
                bool wasBusy = _busy;
                _busy = true;
                try
                {
                    Finish(true);
                }
                finally
                {
                    _busy = wasBusy;
                }

                Start(request);
                return true;
            }

            if (request.Priority == StoryPriority.Low)
            {
                Log.Debug(StoryLog.Channel, "Dropped low priority sequence '" + request.Sequence.Id + "' (busy).");
                return false;
            }

            int samePriority = 0;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].Priority == request.Priority)
                {
                    samePriority++;
                }
            }

            if (samePriority >= MaxQueuedPerPriority)
            {
                Log.Debug(StoryLog.Channel, "Dropped sequence '" + request.Sequence.Id + "': queue for " + request.Priority + " is full.");
                return false;
            }

            _queue.Add(request);
            return true;
        }

        private bool ShouldInterrupt(StoryPriority incoming)
        {
            if (incoming == StoryPriority.Critical)
            {
                return _rootPriority != StoryPriority.Critical;
            }

            return incoming == StoryPriority.High && _rootPriority <= StoryPriority.Normal && _root.Interruptible;
        }

        private void StartNextQueued()
        {
            int best = -1;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (best < 0 || _queue[i].Priority > _queue[best].Priority)
                {
                    best = i; // FIFO within a priority: first found wins ties.
                }
            }

            if (best < 0)
            {
                return;
            }

            PendingRequest next = _queue[best];
            _queue.RemoveAt(best);
            Start(next);
        }

        private void Start(in PendingRequest request)
        {
            ResolveLateServices();
            _running = true;
            _root = request.Sequence;
            _rootPriority = request.Priority;
            _anchor = request.Anchor;
            _mode = Mode.Advance;
            _lineActive = false;
            _choice = null;

            _busy = true;
            try
            {
                _runner.Start(request.Sequence.Id);
            }
            catch (Exception exception)
            {
                Log.Exception(StoryLog.Channel, exception, "Could not start sequence '" + request.Sequence.Id + "'.");
                _busy = false;
                Finish(true);
                return;
            }
            finally
            {
                _busy = false;
            }

            _busy = true;
            try
            {
                _eventBus.Publish(new StorySequenceStarted(request.Sequence.Id, request.Sequence.Channel, request.Priority));
            }
            finally
            {
                _busy = false;
            }
        }

        private void RunActions()
        {
            _busy = true;
            try
            {
                for (int i = 0; i < MaxActionsPerTick && _running && _mode == Mode.Advance; i++)
                {
                    DialogueAction action;
                    try
                    {
                        action = _runner.Next();
                    }
                    catch (Exception exception)
                    {
                        Log.Exception(StoryLog.Channel, exception, "Sequence '" + _root.Id + "' failed.");
                        Finish(true);
                        return;
                    }

                    Execute(action);
                }
            }
            finally
            {
                _busy = false;
            }
        }

        private void Execute(in DialogueAction action)
        {
            ScriptCommand command = action.Command;
            string sequenceId = action.Sequence != null ? action.Sequence.Id : _root.Id;
            switch (action.Type)
            {
                case DialogueActionType.End:
                    Finish(false);
                    break;
                case DialogueActionType.Line:
                    BeginLine(command, action.Sequence);
                    break;
                case DialogueActionType.Wait:
                    if (command.Number > 0f)
                    {
                        _waitRemaining = command.Number;
                        _mode = Mode.Wait;
                    }

                    break;
                case DialogueActionType.Sfx:
                    PlaySfx(command.Argument);
                    break;
                case DialogueActionType.Music:
                    _eventBus.Publish(new StoryScriptEventRaised(StoryScriptEventKind.Music, command.Argument, sequenceId));
                    break;
                case DialogueActionType.Event:
                    _eventBus.Publish(new StoryScriptEventRaised(StoryScriptEventKind.Event, command.Argument, sequenceId));
                    break;
                case DialogueActionType.Beat:
                    _eventBus.Publish(new StoryBeatReached(command.Argument));
                    break;
                case DialogueActionType.Autosave:
                    _eventBus.Publish(new AutosaveRequested(command.Argument));
                    break;
                case DialogueActionType.Stress:
                    _eventBus.Publish(new StressImpulse(command.Number, sequenceId));
                    break;
                case DialogueActionType.Distort:
                    if (TryMapDistortion(command.Argument, out DistortionKind kind))
                    {
                        _eventBus.Publish(new PerceptionDistortionRequested(kind, command.Number, command.Duration));
                    }
                    else
                    {
                        Log.Error(StoryLog.Channel, "Unknown distortion '" + command.Argument + "' in " + sequenceId + ".");
                    }

                    break;
                case DialogueActionType.Choice:
                    BeginChoice(command, sequenceId);
                    break;
            }
        }

        // ---------------------------------------------------------------- Lines

        private void BeginLine(ScriptCommand command, DialogueSequence sequence)
        {
            _lineId = command.LineId;
            string text = _localization != null ? _localization.Get(command.LineId) : command.TextEn;
            _layout = GetLayout(text);

            _speakerName = command.Speaker;
            _speakerColor = string.Empty;
            if (_content.TryGetSpeaker(command.Speaker, out SpeakerInfo speaker))
            {
                string language = _localization != null ? _localization.CurrentLanguage : LocalizationTable.German;
                _speakerName = speaker.DisplayName(language, _state != null ? _state.State : null);
                _speakerColor = speaker.Color;
            }

            _hasVo = false;
            _voHandle = default;
            string cueId = GetVoCueId(command.LineId);
            if (_audio != null && cueId != null && _audio.HasCue(cueId))
            {
                AudioCueRequest request = BuildVoRequest(cueId, sequence != null ? sequence.Channel : _root.Channel);
                _voHandle = _audio.Play(in request);
                _hasVo = _voHandle.IsValid;
            }

            _lineActive = true;
            _lineElapsed = 0f;
            _pageIndex = -1;
            _mode = Mode.Line;
            ShowPage(0);
        }

        private void UpdateLine(float deltaTime)
        {
            _lineElapsed += deltaTime;
            int pageCount = _layout.Pages.Length;
            while (_pageIndex + 1 < pageCount && _lineElapsed >= _layout.StartOffsets[_pageIndex + 1])
            {
                ShowPage(_pageIndex + 1);
            }

            bool textDone = _lineElapsed >= _layout.TotalSeconds;
            bool voDone = !_hasVo || _audio == null || !_audio.IsPlaying(_voHandle);
            if (textDone && !voDone && _lineElapsed >= _layout.TotalSeconds * VoOverrunFactor + VoOverrunSeconds)
            {
                // Safety net against looping/stuck VO cues: never block a sequence forever.
                Log.Warning(StoryLog.Channel, "VO of '" + _lineId + "' still playing after " + _lineElapsed + " s; line ended.");
                voDone = true;
            }

            if (textDone && voDone)
            {
                EndLine();
                _mode = Mode.Advance;
            }
        }

        private void ShowPage(int index)
        {
            _pageIndex = index;
            if (_layout.Pages.Length == 0)
            {
                return;
            }

            bool last = index == _layout.Pages.Length - 1;
            float duration = last && _hasVo ? 0f : _layout.Durations[index]; // 0 = until cleared (VO may run longer).
            string channel = _runner.CurrentSequence != null ? _runner.CurrentSequence.Channel : _root.Channel;
            _eventBus.Publish(new SubtitleRequested(_lineId, _speakerName, _speakerColor, _layout.Pages[index], channel, duration));
        }

        private void EndLine()
        {
            if (!_lineActive)
            {
                return;
            }

            _lineActive = false;
            if (_hasVo && _audio != null && _audio.IsPlaying(_voHandle))
            {
                _audio.Stop(_voHandle, VoStopFadeSeconds);
            }

            _hasVo = false;
            _voHandle = default;
            _eventBus.Publish(new SubtitleCleared(_lineId));
        }

        private LineLayout GetLayout(string text)
        {
            text = text ?? string.Empty;
            if (_layouts.TryGetValue(text, out LineLayout layout))
            {
                return layout;
            }

            List<SubtitlePage> pages = SubtitleFormatter.Paginate(text, SubtitleFormatter.EstimateDuration(text));
            layout = new LineLayout(pages.Count);
            float total = 0f;
            for (int i = 0; i < pages.Count; i++)
            {
                layout.Pages[i] = pages[i].Text;
                layout.StartOffsets[i] = pages[i].StartOffset;
                layout.Durations[i] = pages[i].Duration;
                total = pages[i].StartOffset + pages[i].Duration;
            }

            layout.TotalSeconds = pages.Count == 0 ? SubtitleFormatter.MinPageSeconds : total;
            _layouts.Add(text, layout);
            return layout;
        }

        private string GetVoCueId(string lineId)
        {
            if (string.IsNullOrEmpty(lineId))
            {
                return null;
            }

            if (_voCueIds.TryGetValue(lineId, out string cueId))
            {
                return cueId;
            }

            // "sub.ch02_canteen_004" → "vo.ch02_canteen_004" (SCRIPT_FORMAT §1).
            cueId = lineId.StartsWith("sub.", StringComparison.Ordinal) ? "vo." + lineId.Substring(4) : null;
            _voCueIds.Add(lineId, cueId);
            return cueId;
        }

        private AudioCueRequest BuildVoRequest(string cueId, string channel)
        {
            if (string.Equals(channel, "world", StringComparison.Ordinal) || string.Equals(channel, "creature", StringComparison.Ordinal))
            {
                return BuildSpatialRequest(cueId);
            }

            if (string.Equals(channel, "pa", StringComparison.Ordinal))
            {
                return BuildPaRequest(cueId);
            }

            // inner, radio, log, memory, echo: 2D.
            return AudioCueRequest.UI(cueId);
        }

        // PA announcements come from the nearest powered wall speaker (Audio implements IPaAnchorProvider with PaSpeakerMarker).
        // Without a speaker in range the line stays 2D so it is never lost.
        private AudioCueRequest BuildPaRequest(string cueId)
        {
            if (_anchor != null)
            {
                return AudioCueRequest.Attached(cueId, _anchor);
            }

            if (_paAnchors != null && _player != null && _player.TryGetPose(out PlayerPose pose) &&
                _paAnchors.TryGetPaAnchor(pose.EyePosition, out Transform speaker))
            {
                return AudioCueRequest.Attached(cueId, speaker);
            }

            return AudioCueRequest.UI(cueId);
        }

        private AudioCueRequest BuildSpatialRequest(string cueId)
        {
            if (_anchor != null)
            {
                return AudioCueRequest.Attached(cueId, _anchor);
            }

            if (_player != null && _player.TryGetPose(out PlayerPose pose))
            {
                return AudioCueRequest.At(cueId, pose.EyePosition);
            }

            return AudioCueRequest.UI(cueId);
        }

        private void PlaySfx(string cueId)
        {
            if (_audio == null)
            {
                return;
            }

            AudioCueRequest request = BuildSpatialRequest(cueId);
            _audio.Play(in request);
        }

        // ---------------------------------------------------------------- Choices

        private void BeginChoice(ScriptCommand command, string sequenceId)
        {
            List<ChoiceOption> options = command.Options;
            if (options == null || options.Count == 0)
            {
                Log.Error(StoryLog.Channel, "Choice without options in " + sequenceId + ".");
                Finish(true);
                return;
            }

            _choice = command;
            _choiceElapsed = 0f;
            _choiceToken++;
            if (_choiceToken <= 0)
            {
                _choiceToken = 1;
            }

            // Event-time allocation (once per choice): the view receives an immutable snapshot.
            var ids = new string[options.Count];
            var texts = new string[options.Count];
            int defaultIndex = -1;
            for (int i = 0; i < options.Count; i++)
            {
                ids[i] = options[i].Id;
                texts[i] = _localization != null ? _localization.Get(options[i].Id) : options[i].TextEn;
                if (string.Equals(options[i].Id, command.ChoiceDefault, StringComparison.Ordinal))
                {
                    defaultIndex = i;
                }
            }

            if (defaultIndex < 0 && command.ChoiceTimeout > 0f)
            {
                defaultIndex = 0; // DialogueRunner.ChooseDefault falls back to the first option.
            }

            _mode = Mode.Choice;
            _eventBus.Publish(new ChoiceRequested(_choiceToken, sequenceId, ids, texts, command.ChoiceTimeout, defaultIndex));
        }

        private void UpdateChoice(float deltaTime)
        {
            if (_choice.ChoiceTimeout <= 0f)
            {
                return;
            }

            _choiceElapsed += deltaTime;
            if (_choiceElapsed < _choice.ChoiceTimeout)
            {
                return;
            }

            string id = string.IsNullOrEmpty(_choice.ChoiceDefault) ? _choice.Options[0].Id : _choice.ChoiceDefault;
            ResolveChoice(id, true);
        }

        private void ResolveChoice(string optionId, bool timedOut)
        {
            int token = _choiceToken;
            _busy = true;
            try
            {
                if (timedOut)
                {
                    _runner.ChooseDefault();
                }
                else
                {
                    _runner.Choose(optionId);
                }
            }
            catch (Exception exception)
            {
                Log.Exception(StoryLog.Channel, exception, "Choice '" + optionId + "' failed in '" + _root.Id + "'.");
                _busy = false;
                _eventBus.Publish(new ChoiceClosed(token, string.Empty, timedOut));
                _choice = null;
                Finish(true);
                return;
            }
            finally
            {
                _busy = false;
            }

            _choice = null;
            _mode = Mode.Advance;
            _eventBus.Publish(new ChoiceClosed(token, optionId, timedOut));
        }

        // ---------------------------------------------------------------- Lifecycle helpers

        private void Finish(bool interrupted)
        {
            if (!_running)
            {
                return;
            }

            EndLine();
            if (_mode == Mode.Choice && _choice != null)
            {
                _eventBus.Publish(new ChoiceClosed(_choiceToken, string.Empty, false));
            }

            _runner.Stop();
            _inputLockToken?.Dispose();
            _inputLockToken = null;

            string id = _root.Id;
            _running = false;
            _mode = Mode.Idle;
            _root = null;
            _rootPriority = StoryPriority.Low;
            _anchor = null;
            _choice = null;
            _waitRemaining = 0f;
            _eventBus.Publish(new StorySequenceEnded(id, interrupted));
        }

        private void ProcessDeferred()
        {
            if (_deferred.Count == 0)
            {
                return;
            }

            // Index loop with live Count: starting a sequence can defer further requests (flag handlers), they run here too.
            // Entries are cleared before deciding so the duplicate check does not match the request itself.
            for (int i = 0; i < _deferred.Count; i++)
            {
                PendingRequest request = _deferred[i];
                _deferred[i] = default;
                if (request.Sequence != null)
                {
                    Decide(request);
                }
            }

            _deferred.Clear();
        }

        private void OnSequenceEntered(DialogueSequence sequence)
        {
            // Bark pool members are never "once only": do not fill the save with their played flags.
            if (sequence.Get("pool") == null)
            {
                _state?.MarkPlayed(sequence.Id);
            }
            if (sequence.LocksInput && _inputLockToken == null)
            {
                if (_inputLock == null)
                {
                    _services.TryResolve(out _inputLock);
                }

                if (_inputLock != null)
                {
                    _inputLockToken = _inputLock.Acquire(InputLockReason);
                }
            }
        }

        private void ResolveLateServices()
        {
            // Scene-registered services (player) can appear after boot; resolve on sequence start, never per frame.
            if (_audio == null)
            {
                _services.TryResolve(out _audio);
            }

            if (_player == null)
            {
                _services.TryResolve(out _player);
            }

            if (_inputLock == null)
            {
                _services.TryResolve(out _inputLock);
            }

            if (_paAnchors == null)
            {
                _services.TryResolve(out _paAnchors);
            }
        }

        /// <summary>Maps the @priority metadata value; unknown values are treated as normal.</summary>
        public static StoryPriority ParsePriority(string value)
        {
            switch (value)
            {
                case "low": return StoryPriority.Low;
                case "high": return StoryPriority.High;
                case "critical": return StoryPriority.Critical;
                default: return StoryPriority.Normal;
            }
        }

        /// <summary>Maps DISTORT kinds of the script format to <see cref="DistortionKind"/>.</summary>
        public static bool TryMapDistortion(string name, out DistortionKind kind)
        {
            switch (name)
            {
                case "tunnel_vision": kind = DistortionKind.TunnelVision; return true;
                case "resonance_shift": kind = DistortionKind.ResonanceShift; return true;
                case "concussion": kind = DistortionKind.Concussion; return true;
                case "flashback": kind = DistortionKind.Flashback; return true;
                case "reality_glitch": kind = DistortionKind.RealityGlitch; return true;
                default: kind = DistortionKind.TunnelVision; return false;
            }
        }

        private readonly struct PendingRequest
        {
            public PendingRequest(DialogueSequence sequence, StoryPriority priority, Transform anchor)
            {
                Sequence = sequence;
                Priority = priority;
                Anchor = anchor;
            }

            public DialogueSequence Sequence { get; }

            public StoryPriority Priority { get; }

            public Transform Anchor { get; }
        }

        private sealed class LineLayout
        {
            public LineLayout(int pageCount)
            {
                Pages = new string[pageCount];
                StartOffsets = new float[pageCount];
                Durations = new float[pageCount];
            }

            public string[] Pages { get; }

            public float[] StartOffsets { get; }

            public float[] Durations { get; }

            public float TotalSeconds { get; set; }
        }
    }
}
