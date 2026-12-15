using System;
using System.Collections.Generic;
using System.Globalization;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Settings;
using HollowBelow.Story.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.Story
{
    /// <summary>
    /// Story UI (UI Toolkit, ADR-010): subtitles, sound captions, dialogue choices and the document reading view.
    /// Builds its visual tree in code on the assigned <see cref="UIDocument"/>; reacts only to Story events
    /// (<see cref="SubtitleRequested"/>, <see cref="SubtitleCleared"/>, <see cref="ChoiceRequested"/>, <see cref="ChoiceClosed"/>,
    /// <see cref="DocumentOpenRequested"/>, <see cref="SoundCaptionRaised"/>) and to accessibility settings
    /// (subtitles on/off, scale, background opacity, speaker names, sound captions – live via <see cref="SettingChanged"/>).
    /// One instance, spawned by the Story installer from Resources "HollowBelow/StoryOverlay". Update is allocation-free.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryOverlay : MonoBehaviour
    {
        public const int MaxChoices = 6;
        private const string ChoiceLockReason = "story.choice";
        private const string DocumentLockReason = "story.document";
        private const int MaxDocumentPageChars = 900;

        private static readonly Color DefaultTextColor = new Color(0.94f, 0.93f, 0.89f, 1f);
        private static readonly Color PaperColor = new Color(0.91f, 0.89f, 0.84f, 1f);
        private static readonly Color InkColor = new Color(0.12f, 0.11f, 0.10f, 1f);
        private static readonly Color TimerColor = new Color(0.85f, 0.82f, 0.74f, 0.9f);

        [SerializeField, Tooltip("UIDocument with the story PanelSettings (created by 'Hollow Below/Story/Create Overlay Prefab').")]
        private UIDocument _document;

        [SerializeField, Tooltip("Subtitle font size in px at subtitle scale 1 (reference resolution 1920x1080).")]
        private float _baseFontSize = 30f;

        [SerializeField, Tooltip("How long a sound caption stays visible (unscaled seconds).")]
        private float _captionSeconds = 3f;

        private readonly List<IDisposable> _subscriptions = new List<IDisposable>(8);
        private readonly Dictionary<string, Color> _colorCache = new Dictionary<string, Color>(StringComparer.Ordinal);
        private readonly Button[] _choiceButtons = new Button[MaxChoices];
        private readonly List<string> _documentPages = new List<string>(4);
        private string[] _timerTexts = Array.Empty<string>();
        private Action _focusDocumentAction;
        private Action _focusFirstChoiceAction;
        private bool _setupDone;

        private ILocalizationService _localization;
        private ISettingsService _settings;
        private SequencePlayer _player;
        private StoryContentService _content;
        private IEventBus _eventBus;

        private VisualElement _container;
        private VisualElement _root;
        private readonly StoryUiTheme _theme = new StoryUiTheme();
        private Label _captionLabel;
        private VisualElement _subtitleBox;
        private VisualElement _skipCatcher;
        private Label _skipHint;
        private bool _skipActive;
        private bool _skipHintVisible;
        private Label _speakerLabel;
        private Label _subtitleLabel;
        private VisualElement _choicePanel;
        private VisualElement _timerTrack;
        private VisualElement _timerFill;
        private Label _timerLabel;
        private VisualElement _documentPanel;
        private Label _documentTitle;
        private Label _documentAuthor;
        private Label _documentBody;
        private Label _documentPageLabel;
        private Button _documentPrev;
        private Button _documentNext;
        private Button _documentClose;

        // Settings cache
        private bool _subtitlesEnabled = true;
        private bool _speakerNames = true;
        private bool _soundCaptions;
        private float _subtitleScale = 1f;
        private float _backgroundOpacity = 0.6f;

        // Subtitle state
        private bool _hasSubtitle;
        private string _subtitleLineId = string.Empty;
        private float _subtitleRemaining;
        private bool _subtitleTimed;

        // Caption state
        private bool _captionVisible;
        private float _captionRemaining;

        // Choice state
        private bool _choiceVisible;
        private int _choiceToken;
        private int _choiceCount;
        private float _choiceTimeout;
        private int _timerSecondsShown = -1;
        private IDisposable _choiceLock;

        // Document state
        private string _documentId;
        private int _documentPage;
        private IDisposable _documentLock;

        /// <summary>True while the document reading view is open.</summary>
        public bool IsDocumentOpen => _documentId != null;

        private void Reset()
        {
            _document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            _setupDone = false;
            TrySetup();
        }

        /// <summary>
        /// Resolves services, builds the tree and subscribes. Retried from Update while the UIDocument has no root yet
        /// (component enable order on instantiation is not guaranteed).
        /// </summary>
        private void TrySetup()
        {
            if (_document == null)
            {
                _document = GetComponent<UIDocument>();
            }

            if (_document == null)
            {
                Log.Error(StoryLog.Channel, "StoryOverlay needs a UIDocument with PanelSettings.");
                enabled = false;
                return;
            }

            if (!Game.IsReady)
            {
                Log.Error(StoryLog.Channel, "StoryOverlay enabled before the game booted.");
                enabled = false;
                return;
            }

            VisualElement root = _document.rootVisualElement;
            if (root == null)
            {
                return;
            }

            Game.Services.TryResolve(out _localization);
            Game.Services.TryResolve(out _settings);
            Game.Services.TryResolve(out _player);
            Game.Services.TryResolve(out _content);
            _eventBus = Game.Events;
            _focusDocumentAction = _focusDocumentAction ?? FocusDocumentButton;
            _focusFirstChoiceAction = _focusFirstChoiceAction ?? FocusFirstChoice;

            _root = root;
            _theme.Reset();
            BuildTree(root);
            ReadSettings();
            ApplySettings();
            RefreshStaticTexts();

            if (_eventBus != null)
            {
                _subscriptions.Add(_eventBus.Subscribe<SubtitleRequested>(OnSubtitleRequested));
                _subscriptions.Add(_eventBus.Subscribe<SubtitleCleared>(OnSubtitleCleared));
                _subscriptions.Add(_eventBus.Subscribe<ChoiceRequested>(OnChoiceRequested));
                _subscriptions.Add(_eventBus.Subscribe<ChoiceClosed>(OnChoiceClosed));
                _subscriptions.Add(_eventBus.Subscribe<DocumentOpenRequested>(OnDocumentOpenRequested));
                _subscriptions.Add(_eventBus.Subscribe<SoundCaptionRaised>(OnSoundCaptionRaised));
                _subscriptions.Add(_eventBus.Subscribe<SettingChanged>(OnSettingChanged));
                _subscriptions.Add(_eventBus.Subscribe<LanguageChanged>(OnLanguageChanged));
            }

            _setupDone = true;
        }

        private void OnDisable()
        {
            _setupDone = false;
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
            ReleaseLock(ref _choiceLock);
            ReleaseLock(ref _documentLock);
            _documentId = null;
            _choiceVisible = false;
            _hasSubtitle = false;
            _captionVisible = false;
            _skipActive = false;
            _skipHintVisible = false;
            if (_container != null)
            {
                _container.RemoveFromHierarchy();
                _container = null;
            }
        }

        private void Update()
        {
            if (!_setupDone)
            {
                TrySetup();
                if (!_setupDone)
                {
                    return;
                }
            }

            if (_hasSubtitle && _subtitleTimed)
            {
                _subtitleRemaining -= Time.deltaTime;
                if (_subtitleRemaining <= 0f)
                {
                    _hasSubtitle = false;
                    UpdateSubtitleVisibility();
                }
            }

            if (_captionVisible)
            {
                _captionRemaining -= Time.unscaledDeltaTime;
                if (_captionRemaining <= 0f)
                {
                    _captionVisible = false;
                    SetDisplay(_captionLabel, false);
                }
            }

            if (_choiceVisible)
            {
                UpdateChoiceTimer();
            }

            UpdateSkip();
            _theme.Poll(_root, Time.unscaledTime);
        }

        // Locked cutscene lines can be skipped with Submit (ui.story.skip). The catcher is focused only on state changes.
        private void UpdateSkip()
        {
            bool active = _player != null && _player.IsLockingInput && !_choiceVisible && _documentId == null;
            if (active != _skipActive)
            {
                _skipActive = active;
                if (active)
                {
                    _skipCatcher.Focus();
                }
                else if (_skipCatcher.focusController != null && _skipCatcher.focusController.focusedElement == _skipCatcher)
                {
                    _skipCatcher.Blur();
                }
            }

            bool hint = active && _player.CanSkipLine;
            if (hint != _skipHintVisible)
            {
                _skipHintVisible = hint;
                SetDisplay(_skipHint, hint);
            }
        }

        private void OnSkipSubmit(NavigationSubmitEvent evt)
        {
            if (TrySkipLine())
            {
                evt.StopPropagation();
            }
        }

        private void OnSkipKeyDown(KeyDownEvent evt)
        {
            if ((evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter || evt.keyCode == KeyCode.Space) && TrySkipLine())
            {
                evt.StopPropagation();
            }
        }

        private bool TrySkipLine() => _skipActive && _player != null && _player.SkipLine();

        // ------------------------------------------------------------------ Subtitles & captions

        private void OnSubtitleRequested(SubtitleRequested evt)
        {
            _subtitleLineId = evt.LineId;
            _subtitleLabel.text = evt.Text;
            _speakerLabel.text = evt.SpeakerName;
            _speakerLabel.style.color = ResolveColor(evt.SpeakerColor);
            bool italic = string.Equals(evt.Channel, "inner", StringComparison.Ordinal) || string.Equals(evt.Channel, "memory", StringComparison.Ordinal);
            _subtitleLabel.style.unityFontStyleAndWeight = italic ? FontStyle.Italic : FontStyle.Normal;
            _hasSubtitle = evt.Text.Length > 0;
            _subtitleTimed = evt.DurationSeconds > 0f;
            _subtitleRemaining = evt.DurationSeconds;
            UpdateSubtitleVisibility();
        }

        private void OnSubtitleCleared(SubtitleCleared evt)
        {
            if (evt.LineId.Length > 0 && !string.Equals(evt.LineId, _subtitleLineId, StringComparison.Ordinal))
            {
                return;
            }

            _hasSubtitle = false;
            UpdateSubtitleVisibility();
        }

        private void UpdateSubtitleVisibility()
        {
            SetDisplay(_subtitleBox, _hasSubtitle && _subtitlesEnabled);
            SetDisplay(_speakerLabel, _speakerNames && _speakerLabel.text.Length > 0);
        }

        private void OnSoundCaptionRaised(SoundCaptionRaised evt)
        {
            if (!_soundCaptions || evt.CaptionKey.Length == 0 || _localization == null)
            {
                return;
            }

            string description = _localization.Get(evt.CaptionKey);
            string direction = evt.DirectionKey.Length > 0 ? _localization.Get(evt.DirectionKey) : null;
            _captionLabel.text = SubtitleFormatter.Caption(description, direction, evt.Uncertain);
            _captionRemaining = _captionSeconds;
            _captionVisible = true;
            SetDisplay(_captionLabel, true);
        }

        // ------------------------------------------------------------------ Choices

        private void OnChoiceRequested(ChoiceRequested evt)
        {
            int count = evt.OptionCount;
            if (count > MaxChoices)
            {
                Log.Error(StoryLog.Channel, "Choice in " + evt.SequenceId + " has " + count + " options; the overlay shows " + MaxChoices + ".");
                count = MaxChoices;
            }

            _choiceToken = evt.ChoiceToken;
            _choiceCount = count;
            _choiceTimeout = evt.TimeoutSeconds;
            for (int i = 0; i < MaxChoices; i++)
            {
                Button button = _choiceButtons[i];
                bool used = i < count;
                SetDisplay(button, used);
                if (used)
                {
                    button.text = evt.OptionTexts[i];
                    button.EnableInClassList("story-choice--default", i == evt.DefaultIndex);
                    button.style.borderLeftWidth = i == evt.DefaultIndex && _choiceTimeout > 0f ? 3f : 0f;
                }
            }

            PrepareTimerTexts(evt);
            SetDisplay(_timerTrack, _choiceTimeout > 0f);
            SetDisplay(_timerLabel, _choiceTimeout > 0f && _timerTexts.Length > 0);
            _timerSecondsShown = -1;
            _choiceVisible = true;
            SetDisplay(_choicePanel, true);
            AcquireLock(ref _choiceLock, ChoiceLockReason);
            // Focus after the next layout pass: elements switched to display Flex this frame cannot take focus yet.
            _choicePanel.schedule.Execute(_focusFirstChoiceAction);

            UpdateChoiceTimer();
        }

        private void OnChoiceClosed(ChoiceClosed evt)
        {
            if (evt.ChoiceToken == _choiceToken)
            {
                HideChoices();
            }
        }

        private void OnChoiceClicked(int index)
        {
            if (!_choiceVisible || index >= _choiceCount || _player == null)
            {
                return;
            }

            if (!_player.Choose(_choiceToken, index))
            {
                HideChoices(); // Stale choice (sequence ended meanwhile).
            }
        }

        private void HideChoices()
        {
            _choiceVisible = false;
            SetDisplay(_choicePanel, false);
            for (int i = 0; i < MaxChoices; i++)
            {
                _choiceButtons[i].Blur();
            }

            ReleaseLock(ref _choiceLock);
        }

        private void UpdateChoiceTimer()
        {
            if (_player == null || _player.CurrentChoiceToken != _choiceToken)
            {
                HideChoices();
                return;
            }

            if (_choiceTimeout <= 0f)
            {
                return;
            }

            float remaining = _player.ChoiceRemainingSeconds;
            float percent = Mathf.Clamp01(remaining / _choiceTimeout) * 100f;
            _timerFill.style.width = Length.Percent(percent);

            int seconds = Mathf.CeilToInt(remaining);
            if (seconds != _timerSecondsShown && seconds >= 0 && seconds < _timerTexts.Length)
            {
                _timerSecondsShown = seconds;
                _timerLabel.text = _timerTexts[seconds];
            }
        }

        private void PrepareTimerTexts(in ChoiceRequested evt)
        {
            _timerTexts = Array.Empty<string>();
            // "Say nothing in {0}s" only fits when the default is the silent option ("[Say nothing]" convention, SCRIPT_FORMAT §1).
            if (evt.TimeoutSeconds <= 0f || evt.DefaultIndex < 0 || evt.DefaultIndex >= evt.OptionCount || _localization == null)
            {
                return;
            }

            string defaultText = evt.OptionTexts[evt.DefaultIndex];
            if (string.IsNullOrEmpty(defaultText) || defaultText[0] != '[')
            {
                return;
            }

            if (!_localization.TryGet("ui.story.choice_timer", out string format))
            {
                return;
            }

            int max = Mathf.CeilToInt(evt.TimeoutSeconds);
            _timerTexts = new string[max + 1];
            for (int i = 0; i <= max; i++)
            {
                try
                {
                    _timerTexts[i] = string.Format(CultureInfo.InvariantCulture, format, i);
                }
                catch (FormatException)
                {
                    Log.Error(StoryLog.Channel, "ui.story.choice_timer has an invalid format: '" + format + "'.");
                    _timerTexts = Array.Empty<string>();
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ Documents

        private void OnDocumentOpenRequested(DocumentOpenRequested evt)
        {
            if (evt.DocumentId.Length == 0)
            {
                return;
            }

            _documentId = evt.DocumentId;
            _documentPage = 0;
            RenderDocument();
            SetDisplay(_documentPanel, true);
            AcquireLock(ref _documentLock, DocumentLockReason);
            _documentPanel.schedule.Execute(_focusDocumentAction);
        }

        private void RenderDocument()
        {
            if (_documentId == null || _localization == null)
            {
                return;
            }

            _documentTitle.text = _localization.Get(_documentId + ".title");
            string author = string.Empty;
            if (_content != null && _content.TryGetDocument(_documentId, out NarrativeDocument document) && !string.IsNullOrEmpty(document.Author))
            {
                author = document.Author;
            }

            _documentAuthor.text = author;
            SetDisplay(_documentAuthor, author.Length > 0);

            SplitPages(_localization.Get(_documentId + ".body"), MaxDocumentPageChars, _documentPages);
            if (_documentPage >= _documentPages.Count)
            {
                _documentPage = _documentPages.Count - 1;
            }

            ShowDocumentPage();
        }

        private void ShowDocumentPage()
        {
            int count = _documentPages.Count;
            _documentBody.text = count > 0 ? _documentPages[_documentPage] : string.Empty;
            bool paged = count > 1;
            SetDisplay(_documentPageLabel, paged);
            SetDisplay(_documentPrev, paged);
            SetDisplay(_documentNext, paged);
            if (paged)
            {
                _documentPageLabel.text = (_documentPage + 1).ToString(CultureInfo.InvariantCulture) + " / " + count.ToString(CultureInfo.InvariantCulture);
                _documentPrev.SetEnabled(_documentPage > 0);
                _documentNext.SetEnabled(_documentPage < count - 1);
            }
        }

        private void ChangeDocumentPage(int delta)
        {
            if (_documentId == null)
            {
                return;
            }

            int page = Mathf.Clamp(_documentPage + delta, 0, Mathf.Max(0, _documentPages.Count - 1));
            if (page == _documentPage)
            {
                return;
            }

            _documentPage = page;
            ShowDocumentPage();
            _documentPanel.schedule.Execute(_focusDocumentAction);
        }

        private void FocusDocumentButton()
        {
            if (_documentId == null || _container == null)
            {
                return;
            }

            if (_documentPages.Count > 1 && _documentPage < _documentPages.Count - 1)
            {
                _documentNext.Focus();
            }
            else
            {
                _documentClose.Focus();
            }
        }

        private void FocusFirstChoice()
        {
            if (_choiceVisible && _choiceCount > 0 && _documentId == null && _container != null)
            {
                _choiceButtons[0].Focus();
            }
        }

        private void CloseDocument()
        {
            if (_documentId == null)
            {
                return;
            }

            _documentId = null;
            _documentClose.Blur();
            SetDisplay(_documentPanel, false);
            ReleaseLock(ref _documentLock);
            if (_choiceVisible)
            {
                _choicePanel.schedule.Execute(_focusFirstChoiceAction);
            }
        }

        private void OnDocumentCancel(NavigationCancelEvent evt)
        {
            CloseDocument();
            evt.StopPropagation();
        }

        private void OnDocumentKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.Escape:
                    CloseDocument();
                    evt.StopPropagation();
                    break;
                case KeyCode.PageDown:
                    ChangeDocumentPage(1);
                    evt.StopPropagation();
                    break;
                case KeyCode.PageUp:
                    ChangeDocumentPage(-1);
                    evt.StopPropagation();
                    break;
            }
        }

        /// <summary>Splits a body into pages at paragraph (blank line) or line boundaries, max. <paramref name="maxChars"/> each.</summary>
        internal static void SplitPages(string body, int maxChars, List<string> pages)
        {
            pages.Clear();
            if (string.IsNullOrEmpty(body))
            {
                pages.Add(string.Empty);
                return;
            }

            int start = 0;
            while (start < body.Length)
            {
                int remaining = body.Length - start;
                if (remaining <= maxChars)
                {
                    pages.Add(body.Substring(start).Trim());
                    break;
                }

                int window = start + maxChars;
                int cut = body.LastIndexOf("\n\n", window, maxChars, StringComparison.Ordinal);
                if (cut <= start)
                {
                    cut = body.LastIndexOf('\n', window, maxChars);
                }

                if (cut <= start)
                {
                    cut = body.LastIndexOf(' ', window, maxChars);
                }

                if (cut <= start)
                {
                    cut = window;
                }

                pages.Add(body.Substring(start, cut - start).Trim());
                start = cut;
                while (start < body.Length && (body[start] == '\n' || body[start] == ' '))
                {
                    start++;
                }
            }
        }

        // ------------------------------------------------------------------ Settings & language

        private void OnSettingChanged(SettingChanged evt)
        {
            string key = evt.Key;
            if (key == SettingKeys.SubtitlesEnabled || key == SettingKeys.SubtitleScale || key == SettingKeys.SubtitleBackground ||
                key == SettingKeys.SpeakerNames || key == SettingKeys.SoundCaptions)
            {
                ReadSettings();
                ApplySettings();
            }
        }

        private void OnLanguageChanged(LanguageChanged evt)
        {
            RefreshStaticTexts();
            if (_documentId != null)
            {
                RenderDocument();
            }
        }

        private void ReadSettings()
        {
            _subtitlesEnabled = ReadBool(SettingKeys.SubtitlesEnabled);
            _speakerNames = ReadBool(SettingKeys.SpeakerNames);
            _soundCaptions = ReadBool(SettingKeys.SoundCaptions);
            _subtitleScale = ReadFloat(SettingKeys.SubtitleScale);
            _backgroundOpacity = ReadFloat(SettingKeys.SubtitleBackground);
        }

        private bool ReadBool(string key)
        {
            bool fallback = SettingKeys.TryGet(key, out SettingDefinition definition) && definition.DefaultBool;
            return _settings != null ? _settings.GetBool(key, fallback) : fallback;
        }

        private float ReadFloat(string key)
        {
            if (!SettingKeys.TryGet(key, out SettingDefinition definition))
            {
                return 1f;
            }

            float value = _settings != null ? _settings.GetFloat(key, definition.DefaultNumber) : definition.DefaultNumber;
            return definition.Clamp(value);
        }

        private void ApplySettings()
        {
            if (_container == null)
            {
                return;
            }

            float size = _baseFontSize * _subtitleScale;
            _subtitleLabel.style.fontSize = size;
            _speakerLabel.style.fontSize = size * 0.8f;
            _captionLabel.style.fontSize = size * 0.85f;
            _subtitleBox.style.backgroundColor = new Color(0f, 0f, 0f, _backgroundOpacity);
            _captionLabel.style.backgroundColor = new Color(0f, 0f, 0f, _backgroundOpacity);
            for (int i = 0; i < MaxChoices; i++)
            {
                _choiceButtons[i].style.fontSize = size * 0.9f;
            }

            if (!_soundCaptions)
            {
                _captionVisible = false;
                SetDisplay(_captionLabel, false);
            }

            UpdateSubtitleVisibility();
        }

        private void RefreshStaticTexts()
        {
            if (_localization == null || _container == null)
            {
                return;
            }

            _documentClose.text = _localization.Get("ui.story.document_close");
            _documentPrev.text = _localization.Get("ui.story.document_prev_page");
            _documentNext.text = _localization.Get("ui.story.document_next_page");
            _skipHint.text = _localization.Get("ui.story.skip");
        }

        // ------------------------------------------------------------------ Tree

        private void BuildTree(VisualElement root)
        {
            root.pickingMode = PickingMode.Ignore;
            _container = new VisualElement { name = "story-overlay", pickingMode = PickingMode.Ignore };
            Stretch(_container);
            root.Add(_container);

            // Bottom-centre column: caption line above the subtitle box.
            var bottom = new VisualElement { name = "story-bottom", pickingMode = PickingMode.Ignore };
            bottom.style.position = Position.Absolute;
            bottom.style.left = Length.Percent(10f);
            bottom.style.right = Length.Percent(10f);
            bottom.style.bottom = Length.Percent(6f);
            bottom.style.flexDirection = FlexDirection.Column;
            bottom.style.alignItems = Align.Center;
            _container.Add(bottom);

            _captionLabel = _theme.Use(CreateLabel("story-caption", DefaultTextColor), "hb-text-caption");
            _captionLabel.style.marginBottom = 8f;
            Pad(_captionLabel, 4f, 12f);
            Round(_captionLabel, 4f);
            SetDisplay(_captionLabel, false);
            bottom.Add(_captionLabel);

            _subtitleBox = new VisualElement { name = "story-subtitle", pickingMode = PickingMode.Ignore };
            _subtitleBox.style.flexDirection = FlexDirection.Column;
            _subtitleBox.style.alignItems = Align.Center;
            _subtitleBox.style.maxWidth = Length.Percent(100f);
            Pad(_subtitleBox, 8f, 18f);
            Round(_subtitleBox, 6f);
            SetDisplay(_subtitleBox, false);
            bottom.Add(_subtitleBox);

            _speakerLabel = CreateLabel("story-speaker", DefaultTextColor);
            StoryUiTheme.Tag(_speakerLabel, "hb-subtitle__speaker"); // speaker colours stay inline (content)
            _speakerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _speakerLabel.style.marginBottom = 2f;
            _subtitleBox.Add(_speakerLabel);

            StoryUiTheme.Tag(_subtitleBox, "hb-subtitle"); // background stays inline: driven by a11y subtitle background setting
            _subtitleLabel = _theme.Use(CreateLabel("story-subtitle-text", DefaultTextColor), "hb-text-body");
            _subtitleBox.Add(_subtitleLabel);

            _skipHint = _theme.Use(CreateLabel("story-skip-hint", TimerColor), "hb-text-caption");
            _skipHint.style.fontSize = 16f;
            _skipHint.style.marginTop = 4f;
            SetDisplay(_skipHint, false);
            bottom.Add(_skipHint);

            // Invisible, focusable receiver for Submit while a locked sequence plays (no InputSystem reference in Story).
            _skipCatcher = new VisualElement { name = "story-skip", focusable = true, pickingMode = PickingMode.Ignore };
            _skipCatcher.style.width = 0f;
            _skipCatcher.style.height = 0f;
            _skipCatcher.RegisterCallback<NavigationSubmitEvent>(OnSkipSubmit);
            _skipCatcher.RegisterCallback<KeyDownEvent>(OnSkipKeyDown);
            _container.Add(_skipCatcher);

            BuildChoicePanel();
            BuildDocumentPanel();
        }

        private void BuildChoicePanel()
        {
            _choicePanel = new VisualElement { name = "story-choices", pickingMode = PickingMode.Ignore };
            _choicePanel.style.position = Position.Absolute;
            _choicePanel.style.left = Length.Percent(30f);
            _choicePanel.style.right = Length.Percent(30f);
            _choicePanel.style.bottom = Length.Percent(24f);
            _choicePanel.style.flexDirection = FlexDirection.Column;
            _choicePanel.style.alignItems = Align.Stretch;
            SetDisplay(_choicePanel, false);
            _container.Add(_choicePanel);

            for (int i = 0; i < MaxChoices; i++)
            {
                int index = i; // Captured once at build time, never per frame.
                var button = new Button(() => OnChoiceClicked(index)) { name = "story-choice-" + i.ToString(CultureInfo.InvariantCulture) };
                button.AddToClassList("story-choice");
                button.style.marginBottom = 6f;
                button.style.color = DefaultTextColor;
                button.style.backgroundColor = new Color(0f, 0f, 0f, 0.7f);
                button.style.borderLeftColor = TimerColor;
                button.style.unityTextAlign = TextAnchor.MiddleLeft;
                button.style.whiteSpace = WhiteSpace.Normal;
                Pad(button, 8f, 14f);
                Round(button, 4f);
                SetDisplay(button, false);
                _theme.Use(button, "hb-button", themeOwnsBackground: true);
                _choiceButtons[i] = button;
                _choicePanel.Add(button);
            }

            _timerTrack = new VisualElement { name = "story-choice-timer", pickingMode = PickingMode.Ignore };
            _timerTrack.style.height = 4f;
            _timerTrack.style.marginTop = 4f;
            _timerTrack.style.backgroundColor = new Color(1f, 1f, 1f, 0.15f);
            _choicePanel.Add(_timerTrack);

            _timerFill = new VisualElement { name = "story-choice-timer-fill", pickingMode = PickingMode.Ignore };
            _timerFill.style.height = Length.Percent(100f);
            _timerFill.style.width = Length.Percent(100f);
            _timerFill.style.backgroundColor = TimerColor;
            _timerTrack.Add(_timerFill);

            _timerLabel = _theme.Use(CreateLabel("story-choice-timer-text", TimerColor), "hb-text-secondary");
            _timerLabel.style.fontSize = 18f;
            _timerLabel.style.marginTop = 4f;
            SetDisplay(_timerLabel, false);
            _choicePanel.Add(_timerLabel);
        }

        private void BuildDocumentPanel()
        {
            _documentPanel = new VisualElement { name = "story-document" };
            Stretch(_documentPanel);
            _documentPanel.style.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            _documentPanel.style.alignItems = Align.Center;
            _documentPanel.style.justifyContent = Justify.Center;
            _documentPanel.RegisterCallback<NavigationCancelEvent>(OnDocumentCancel);
            _documentPanel.RegisterCallback<KeyDownEvent>(OnDocumentKeyDown);
            SetDisplay(_documentPanel, false);
            _container.Add(_documentPanel);

            var paper = new VisualElement { name = "story-document-paper" };
            _theme.Use(paper, "hb-reading-view", themeOwnsBackground: true);
            paper.style.width = Length.Percent(50f);
            paper.style.minWidth = 480f;
            paper.style.maxHeight = Length.Percent(85f);
            paper.style.backgroundColor = PaperColor;
            paper.style.flexDirection = FlexDirection.Column;
            Pad(paper, 32f, 40f);
            Round(paper, 2f);
            _documentPanel.Add(paper);

            _documentTitle = CreateLabel("story-document-title", InkColor);
            _theme.Use(_documentTitle, null); // inherits ink colour from hb-reading-view
            _documentTitle.style.fontSize = 30f;
            _documentTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _documentTitle.style.unityTextAlign = TextAnchor.UpperLeft;
            _documentTitle.style.marginBottom = 4f;
            paper.Add(_documentTitle);

            _documentAuthor = CreateLabel("story-document-author", InkColor);
            _theme.Use(_documentAuthor, null); // inherits ink colour from hb-reading-view
            _documentAuthor.style.fontSize = 18f;
            _documentAuthor.style.unityFontStyleAndWeight = FontStyle.Italic;
            _documentAuthor.style.unityTextAlign = TextAnchor.UpperLeft;
            _documentAuthor.style.marginBottom = 16f;
            paper.Add(_documentAuthor);

            _documentBody = CreateLabel("story-document-body", InkColor);
            _theme.Use(_documentBody, null); // inherits ink colour from hb-reading-view
            _documentBody.style.fontSize = 22f;
            _documentBody.style.unityTextAlign = TextAnchor.UpperLeft;
            _documentBody.style.flexGrow = 1f;
            _documentBody.style.flexShrink = 1f;
            paper.Add(_documentBody);

            var footer = new VisualElement { name = "story-document-footer" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.FlexEnd;
            footer.style.alignItems = Align.Center;
            footer.style.marginTop = 20f;
            paper.Add(footer);

            _documentPrev = CreateDocumentButton("story-document-prev", () => ChangeDocumentPage(-1));
            _theme.Use(_documentPrev, null);
            footer.Add(_documentPrev);

            _documentPageLabel = CreateLabel("story-document-page", InkColor);
            _theme.Use(_documentPageLabel, null); // inherits ink colour from hb-reading-view
            _documentPageLabel.style.fontSize = 18f;
            _documentPageLabel.style.marginLeft = 12f;
            _documentPageLabel.style.marginRight = 12f;
            footer.Add(_documentPageLabel);

            _documentNext = CreateDocumentButton("story-document-next", () => ChangeDocumentPage(1));
            _theme.Use(_documentNext, null);
            footer.Add(_documentNext);

            _documentClose = CreateDocumentButton("story-document-close", CloseDocument);
            _theme.Use(_documentClose, null);
            _documentClose.style.marginLeft = 24f;
            footer.Add(_documentClose);
        }

        private static Button CreateDocumentButton(string name, Action onClick)
        {
            var button = new Button(onClick) { name = name };
            button.style.fontSize = 18f;
            button.style.color = InkColor;
            button.style.backgroundColor = new Color(0f, 0f, 0f, 0.08f);
            Pad(button, 6f, 14f);
            Round(button, 3f);
            return button;
        }

        private static Label CreateLabel(string name, Color color)
        {
            var label = new Label { name = name, pickingMode = PickingMode.Ignore };
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.8f) };
            return label;
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0f;
            element.style.top = 0f;
            element.style.right = 0f;
            element.style.bottom = 0f;
        }

        private static void Pad(VisualElement element, float vertical, float horizontal)
        {
            element.style.paddingTop = vertical;
            element.style.paddingBottom = vertical;
            element.style.paddingLeft = horizontal;
            element.style.paddingRight = horizontal;
        }

        private static void Round(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        private static void SetDisplay(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ------------------------------------------------------------------ Helpers

        private Color ResolveColor(string html)
        {
            if (string.IsNullOrEmpty(html))
            {
                return DefaultTextColor;
            }

            if (_colorCache.TryGetValue(html, out Color color))
            {
                return color;
            }

            if (!ColorUtility.TryParseHtmlString(html, out color))
            {
                Log.Warning(StoryLog.Channel, "Invalid speaker colour '" + html + "'.");
                color = DefaultTextColor;
            }

            _colorCache.Add(html, color);
            return color;
        }

        private void AcquireLock(ref IDisposable token, string reason)
        {
            if (token != null || !Game.IsReady)
            {
                return;
            }

            if (Game.Services.TryResolve(out IPlayerInputLock inputLock))
            {
                token = inputLock.Acquire(reason);
            }
        }

        private static void ReleaseLock(ref IDisposable token)
        {
            token?.Dispose();
            token = null;
        }
    }
}
