using System;
using System.Collections.Generic;
using System.Globalization;
using HollowBelow.Contracts.Localization;
using HollowBelow.Core.Engine;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.Story
{
    /// <summary>
    /// Small diegetic-style HUD for the field recorder (REC/PLAY, time, waveform strip of the recording) and the radio
    /// (channel, interference meter). Shares the overlay's UIDocument; purely visual (no input).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EquipmentView : MonoBehaviour
    {
        private const int Bars = 48;
        private const float RadioVisibleSeconds = 3f;

        [SerializeField] private UIDocument _document;

        private readonly List<IDisposable> _subscriptions = new List<IDisposable>(2);
        private readonly VisualElement[] _bars = new VisualElement[Bars];
        private readonly string[] _secondsTexts = new string[21];
        private ILocalizationService _localization;
        private bool _setupDone;
        private float _radioHide;

        private VisualElement _recorderBox;
        private Label _recorderLabel;
        private VisualElement _waveform;
        private VisualElement _radioBox;
        private Label _radioLabel;
        private VisualElement _interferenceFill;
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
            if (_radioHide > 0f)
            {
                _radioHide -= Time.unscaledDeltaTime;
                if (_radioHide <= 0f) _radioBox.style.display = DisplayStyle.None;
            }
        }

        private void TrySetup()
        {
            if (_document == null) _document = GetComponent<UIDocument>();
            if (_document == null || !Game.IsReady || _document.rootVisualElement == null) return;
            Game.Services.TryResolve(out _localization);
            for (int i = 0; i < _secondsTexts.Length; i++) _secondsTexts[i] = i.ToString("00", CultureInfo.InvariantCulture);
            _root = _document.rootVisualElement;
            Build(_root);
            _subscriptions.Add(Game.Events.Subscribe<RecorderStateChanged>(OnRecorder));
            _subscriptions.Add(Game.Events.Subscribe<RadioStateChanged>(OnRadio));
            _setupDone = true;
        }

        private void OnRecorder(RecorderStateChanged evt)
        {
            bool show = evt.Mode != RecorderMode.Idle || evt.AnalysisVisible;
            _recorderBox.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            int seconds = Mathf.Clamp(Mathf.RoundToInt(evt.Seconds), 0, _secondsTexts.Length - 1);
            string mode = evt.Mode == RecorderMode.Recording ? Text("ui.story.recorder_rec") : evt.Mode == RecorderMode.Playing ? Text("ui.story.recorder_play") : Text("ui.story.recorder_stop");
            _recorderLabel.text = mode + "  00:" + _secondsTexts[seconds];
            bool recording = evt.Mode == RecorderMode.Recording;
            _recorderLabel.EnableInClassList("hb-text-danger", recording); // CVD-safe red from the theme
            if (!_theme.IsThemed) _recorderLabel.style.color = recording ? new Color(0.9f, 0.25f, 0.2f, 1f) : new Color(0.85f, 0.82f, 0.74f, 1f);
            _waveform.style.display = evt.AnalysisVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!evt.AnalysisVisible) return;
            for (int i = 0; i < Bars; i++)
            {
                float level = evt.Levels != null && i < evt.LevelCount ? evt.Levels[i] : 0f;
                _bars[i].style.height = 2f + 38f * level;
            }
        }

        private void OnRadio(RadioStateChanged evt)
        {
            _radioBox.style.display = DisplayStyle.Flex;
            _radioHide = evt.Interference01 > 0f ? float.MaxValue : RadioVisibleSeconds;
            _radioLabel.text = evt.On ? Text("ui.story.radio_channel") + " " + (evt.Channel == 2 ? "2" : "1") : Text("ui.story.radio_off");
            _interferenceFill.style.width = Length.Percent(evt.Interference01 * 100f);
        }

        private string Text(string key) => _localization != null ? _localization.Get(key) : key;

        private void Build(VisualElement root)
        {
            _theme.Reset();
            _recorderBox = new VisualElement { name = "story-recorder", pickingMode = PickingMode.Ignore };
            _recorderBox.style.position = Position.Absolute;
            _recorderBox.style.right = 32f;
            _recorderBox.style.bottom = 32f;
            _recorderBox.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            _recorderBox.style.paddingLeft = 12f;
            _recorderBox.style.paddingRight = 12f;
            _recorderBox.style.paddingTop = 8f;
            _recorderBox.style.paddingBottom = 8f;
            _recorderBox.style.display = DisplayStyle.None;
            _theme.Use(_recorderBox, "hb-panel", themeOwnsBackground: true);
            root.Add(_recorderBox);
            _recorderLabel = new Label { pickingMode = PickingMode.Ignore };
            _recorderLabel.style.fontSize = 18f;
            _theme.Use(_recorderLabel, "hb-text-secondary");
            _recorderBox.Add(_recorderLabel);
            _waveform = new VisualElement { pickingMode = PickingMode.Ignore };
            _waveform.style.flexDirection = FlexDirection.Row;
            _waveform.style.alignItems = Align.FlexEnd;
            _waveform.style.height = 40f;
            _waveform.style.marginTop = 6f;
            _recorderBox.Add(_waveform);
            for (int i = 0; i < Bars; i++)
            {
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.style.width = 3f;
                bar.style.marginRight = 1f;
                bar.style.height = 2f;
                bar.style.backgroundColor = new Color(0.62f, 0.93f, 0.72f, 1f);
                _bars[i] = bar;
                _waveform.Add(bar);
            }

            _radioBox = new VisualElement { name = "story-radio", pickingMode = PickingMode.Ignore };
            _radioBox.style.position = Position.Absolute;
            _radioBox.style.left = 32f;
            _radioBox.style.bottom = 32f;
            _radioBox.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            _radioBox.style.paddingLeft = 12f;
            _radioBox.style.paddingRight = 12f;
            _radioBox.style.paddingTop = 8f;
            _radioBox.style.paddingBottom = 8f;
            _radioBox.style.width = 180f;
            _radioBox.style.display = DisplayStyle.None;
            _theme.Use(_radioBox, "hb-panel", themeOwnsBackground: true);
            root.Add(_radioBox);
            _radioLabel = new Label { pickingMode = PickingMode.Ignore };
            _radioLabel.style.fontSize = 18f;
            _radioLabel.style.color = new Color(0.85f, 0.82f, 0.74f, 1f);
            _theme.Use(_radioLabel, "hb-text-secondary");
            _radioBox.Add(_radioLabel);
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.height = 4f;
            track.style.marginTop = 6f;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.15f);
            _theme.Use(track, "hb-meter", themeOwnsBackground: true);
            StoryUiTheme.Tag(track, "hb-meter--danger");
            _radioBox.Add(track);
            _interferenceFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _interferenceFill.style.height = 4f;
            _interferenceFill.style.backgroundColor = new Color(0.9f, 0.35f, 0.25f, 1f);
            _theme.Use(_interferenceFill, "hb-meter__fill", themeOwnsBackground: true);
            track.Add(_interferenceFill);
        }
    }
}
