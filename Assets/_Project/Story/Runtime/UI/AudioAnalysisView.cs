using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Core.Engine;
using HollowBelow.Story.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.Story
{
    /// <summary>
    /// Display of the tape analysis station (ADR-023: logic gameplay-ai, presentation story-audio): speed, direction, filter,
    /// clarity meter and the transcript revealed as far as clarity allows (<see cref="TextReveal"/>). Hidden again on
    /// PuzzleSolved or after a pause without changes. Shares the overlay's UIDocument; takes no input (the station has its own controls).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioAnalysisView : MonoBehaviour
    {
        public const float IdleHideSeconds = 12f;

        [SerializeField] private UIDocument _document;

        private readonly List<IDisposable> _subscriptions = new List<IDisposable>(2);
        private readonly StringBuilder _builder = new StringBuilder(256);
        private ILocalizationService _localization;
        private StoryContentService _content;
        private bool _setupDone;
        private bool _visible;
        private float _idle;
        private string _puzzleId = string.Empty;
        private string _recordingId = string.Empty;
        private string _transcript = string.Empty;
        private int _seed;

        private VisualElement _panel;
        private Label _parameters;
        private VisualElement _clarityFill;
        private Label _transcriptLabel;
        private VisualElement _root;
        private readonly StoryUiTheme _theme = new StoryUiTheme();

        private void OnEnable()
        {
            _setupDone = false;
            TrySetup();
        }

        private void OnDisable()
        {
            for (int i = 0; i < _subscriptions.Count; i++) _subscriptions[i].Dispose();
            _subscriptions.Clear();
            _setupDone = false;
        }

        private void Update()
        {
            if (!_setupDone)
            {
                TrySetup();
                return;
            }
            _theme.Poll(_root, Time.unscaledTime);
            if (!_visible) return;
            _idle += Time.unscaledDeltaTime;
            if (_idle >= IdleHideSeconds) Hide();
        }

        private void TrySetup()
        {
            if (_document == null) _document = GetComponent<UIDocument>();
            if (_document == null || !Game.IsReady || _document.rootVisualElement == null) return;
            Game.Services.TryResolve(out _localization);
            Game.Services.TryResolve(out _content);
            _root = _document.rootVisualElement;
            Build(_root);
            _subscriptions.Add(Game.Events.Subscribe<AudioAnalysisChanged>(OnChanged));
            _subscriptions.Add(Game.Events.Subscribe<PuzzleSolved>(OnSolved));
            _setupDone = true;
        }

        private void OnChanged(AudioAnalysisChanged evt)
        {
            _idle = 0f;
            if (!string.Equals(evt.RecordingId, _recordingId, StringComparison.Ordinal))
            {
                _recordingId = evt.RecordingId;
                _puzzleId = evt.PuzzleId;
                _transcript = BuildTranscript(evt.RecordingId);
                _seed = evt.RecordingId.GetHashCode();
            }
            _parameters.text = Text("ui.story.analysis_speed") + " " + evt.PlaybackSpeed.ToString("0.00", CultureInfo.InvariantCulture) + "×   " +
                Text(evt.Reversed ? "ui.story.analysis_reverse" : "ui.story.analysis_forward") + "   " +
                Text("ui.story.analysis_filter") + " " + BandName(evt.Band);
            _clarityFill.style.width = Length.Percent(evt.Clarity01 * 100f);
            _transcriptLabel.text = TextReveal.Mask(_transcript, evt.Clarity01, _seed);
            _panel.style.display = DisplayStyle.Flex;
            _visible = true;
        }

        private void OnSolved(PuzzleSolved evt)
        {
            if (!string.Equals(evt.PuzzleId, _puzzleId, StringComparison.Ordinal)) return;
            _transcriptLabel.text = _transcript;
            _clarityFill.style.width = Length.Percent(100f);
            _idle = IdleHideSeconds - 4f; // keep the solved text readable for a moment
        }

        private void Hide()
        {
            _panel.style.display = DisplayStyle.None;
            _visible = false;
            _recordingId = string.Empty;
        }

        private string BuildTranscript(string recordingId)
        {
            _builder.Clear();
            if (_content != null && ContentRouting.TryMapRecording(recordingId, out string sequenceId) && _content.TryGetSequence(sequenceId, out DialogueSequence sequence))
            {
                for (int i = 0; i < sequence.Commands.Count; i++)
                {
                    var command = sequence.Commands[i];
                    if (command.Type != ScriptCommandType.Line) continue;
                    if (_builder.Length > 0) _builder.Append(' ');
                    _builder.Append(_localization != null ? _localization.Get(command.LineId) : command.TextEn);
                }
            }
            return _builder.ToString();
        }

        private string BandName(AudioFilterBand band)
        {
            switch (band)
            {
                case AudioFilterBand.LowPass: return Text("ui.story.analysis_lowpass");
                case AudioFilterBand.BandPass: return Text("ui.story.analysis_bandpass");
                case AudioFilterBand.HighPass: return Text("ui.story.analysis_highpass");
                case AudioFilterBand.Notch: return Text("ui.story.analysis_notch");
                default: return Text("ui.story.analysis_none");
            }
        }

        private string Text(string key) => _localization != null ? _localization.Get(key) : key;

        private void Build(VisualElement root)
        {
            _theme.Reset();
            _panel = new VisualElement { name = "story-analysis", pickingMode = PickingMode.Ignore };
            _panel.style.position = Position.Absolute;
            _panel.style.left = Length.Percent(20f);
            _panel.style.right = Length.Percent(20f);
            _panel.style.top = Length.Percent(6f);
            _panel.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.82f);
            _panel.style.paddingTop = 14f;
            _panel.style.paddingBottom = 14f;
            _panel.style.paddingLeft = 20f;
            _panel.style.paddingRight = 20f;
            _panel.style.display = DisplayStyle.None;
            _theme.Use(_panel, "hb-panel", themeOwnsBackground: true);
            root.Add(_panel);

            _parameters = new Label { pickingMode = PickingMode.Ignore };
            _parameters.style.color = new Color(0.85f, 0.82f, 0.74f, 1f);
            _parameters.style.fontSize = 18f;
            _theme.Use(_parameters, "hb-text-secondary");
            _panel.Add(_parameters);

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.height = 6f;
            track.style.marginTop = 8f;
            track.style.marginBottom = 10f;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.15f);
            _theme.Use(track, "hb-meter", themeOwnsBackground: true);
            StoryUiTheme.Tag(track, "hb-meter--safe");
            _panel.Add(track);
            _clarityFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _clarityFill.style.height = 6f;
            _clarityFill.style.backgroundColor = new Color(0.62f, 0.93f, 0.72f, 1f);
            _theme.Use(_clarityFill, "hb-meter__fill", themeOwnsBackground: true);
            track.Add(_clarityFill);

            _transcriptLabel = new Label { pickingMode = PickingMode.Ignore };
            _transcriptLabel.style.color = new Color(0.94f, 0.93f, 0.89f, 1f);
            _transcriptLabel.style.fontSize = 22f;
            _transcriptLabel.style.whiteSpace = WhiteSpace.Normal;
            _theme.Use(_transcriptLabel, "hb-text-body");
            _panel.Add(_transcriptLabel);
        }
    }
}
