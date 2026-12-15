using System;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Story.Domain;

namespace HollowBelow.Story
{
    /// <summary>Raised whenever the active terminal session changes (opened, logged in, navigated, closed). Read state from TerminalController.</summary>
    public readonly struct TerminalViewChanged
    {
        public TerminalViewChanged(string terminalId, bool open)
        {
            TerminalId = terminalId ?? string.Empty;
            Open = open;
        }

        public string TerminalId { get; }

        public bool Open { get; }
    }

    /// <summary>
    /// Runs terminal sessions (ADR-023: terminals belong to story-audio). Logins are remembered per user name in the story state
    /// (flag.login.&lt;user&gt;), so a second terminal of the same user ("session restored") opens directly. Puzzle requirements are
    /// checked through IPuzzleQuery; documents and dialogue go through the StoryDirector.
    /// </summary>
    public sealed class TerminalController : IInitializable
    {
        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private StoryContentService _content;
        private StoryStateService _state;
        private StoryDirector _director;
        private IPuzzleQuery _puzzles;
        private Func<string, bool> _puzzleSolved;

        public TerminalController(IServiceRegistry services, IEventBus events)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        /// <summary>Active session, null when no terminal is open.</summary>
        public TerminalSession Session { get; private set; }

        /// <summary>Result of the last opened node (for the view's status line).</summary>
        public TerminalOpenResult LastResult { get; private set; } = TerminalOpenResult.InvalidIndex;

        /// <summary>Text node currently shown, null when none.</summary>
        public TerminalNode ShownText { get; private set; }

        public void Initialize()
        {
            _services.TryResolve(out _content);
            _services.TryResolve(out _state);
            _services.TryResolve(out _director);
            _puzzleSolved = IsPuzzleSolved;
        }

        public bool Open(string terminalId)
        {
            if (_state == null)
            {
                Log.Error(StoryLog.Channel, "TerminalController: story state missing.");
                return false;
            }

            if (_content == null || !_content.Database.TryGetTerminal(terminalId, out TerminalDefinition definition))
            {
                Log.Error(StoryLog.Channel, "Unknown terminal '" + terminalId + "'.");
                return false;
            }

            bool loggedIn = definition.Login == null || _state.GetFlag(LoginFlag(definition.Login.User));
            Session = new TerminalSession(definition, new StoryTerminalWorld(_state.State, _puzzleSolved), loggedIn);
            ShownText = null;
            LastResult = TerminalOpenResult.InvalidIndex;
            PlayCue("sfx.ui.document_open");
            _events.Publish(new TerminalViewChanged(definition.Id, true));
            return true;
        }

        public bool Login(string user, string password)
        {
            if (Session == null) return false;
            bool ok = Session.TryLogin(user, password);
            if (ok && Session.Definition.Login != null && _state != null) _state.SetFlag(LoginFlag(Session.Definition.Login.User), true);
            PlayCue(ok ? "sfx.ui.confirm" : "sfx.ui.back");
            _events.Publish(new TerminalViewChanged(Session.Definition.Id, true));
            return ok;
        }

        public void OpenNode(int index)
        {
            if (Session == null) return;
            ShownText = null;
            LastResult = Session.Open(index, out TerminalNode node);
            switch (LastResult)
            {
                case TerminalOpenResult.ShowDocument:
                    _director?.ReadDocument(node.DocumentId);
                    break;
                case TerminalOpenResult.ShowText:
                    ShownText = node;
                    break;
                case TerminalOpenResult.StartDialogue:
                    _director?.Play(node.SequenceId);
                    break;
                case TerminalOpenResult.ActionExecuted:
                    if (!string.IsNullOrEmpty(node.SequenceId)) _director?.Play(node.SequenceId);
                    break;
            }
            PlayCue(LastResult == TerminalOpenResult.ActionBlocked ? "sfx.ui.back" : "sfx.ui.focus");
            _events.Publish(new TerminalViewChanged(Session.Definition.Id, true));
        }

        public void Back()
        {
            if (Session == null) return;
            ShownText = null;
            if (!Session.Back())
            {
                Close();
                return;
            }
            _events.Publish(new TerminalViewChanged(Session.Definition.Id, true));
        }

        public void Close()
        {
            if (Session == null) return;
            string id = Session.Definition.Id;
            Session = null;
            ShownText = null;
            PlayCue("sfx.ui.document_close");
            _events.Publish(new TerminalViewChanged(id, false));
        }

        /// <summary>"flag.login.&lt;user&gt;" – users are lowercase names such as "mosei".</summary>
        public static string LoginFlag(string user) => "flag.login." + (user ?? string.Empty).Trim().ToLowerInvariant();

        private bool IsPuzzleSolved(string puzzleId)
        {
            if (_puzzles == null) _services.TryResolve(out _puzzles);
            return _puzzles != null && _puzzles.IsSolved(puzzleId);
        }

        private void PlayCue(string cueId)
        {
            if (_services.TryResolve(out IAudioCueService audio) && audio.HasCue(cueId)) audio.Play(AudioCueRequest.UI(cueId));
        }
    }
}
