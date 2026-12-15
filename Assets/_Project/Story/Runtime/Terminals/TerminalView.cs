using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Player;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Story.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.Story
{
    /// <summary>
    /// Terminal screen (UI Toolkit, ADR-010): login form, menu of nodes, inline texts, status line. Lives on the story overlay
    /// prefab next to <see cref="StoryOverlay"/> and shares its UIDocument. Holds an input lock while open; Escape/Cancel goes back.
    /// Documents opened from a terminal use the overlay's reading view on top.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TerminalView : MonoBehaviour
    {
        public const int MaxNodes = 10;
        private const string LockReason = "story.terminal";
        private static readonly Color ScreenColor = new Color(0.02f, 0.05f, 0.04f, 0.96f);
        private static readonly Color TextColor = new Color(0.62f, 0.93f, 0.72f, 1f);
        private static readonly Color DimColor = new Color(0.45f, 0.65f, 0.52f, 1f);

        [SerializeField] private UIDocument _document;

        private readonly Button[] _nodeButtons = new Button[MaxNodes];
        private readonly StoryUiTheme _theme = new StoryUiTheme();
        private VisualElement _root;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>(3);
        private TerminalController _controller;
        private ILocalizationService _localization;
        private IDisposable _lock;
        private bool _setupDone;
        private bool _loginVisible;

        private VisualElement _panel;
        private Label _header;
        private VisualElement _loginBox;
        private TextField _userField;
        private TextField _passwordField;
        private Button _loginButton;
        private Label _hintLabel;
        private VisualElement _menuBox;
        private Label _textLabel;
        private Label _statusLabel;
        private Button _backButton;

        private void OnEnable()
        {
            _setupDone = false;
            TrySetup();
        }

        private void Update()
        {
            if (!_setupDone) TrySetup();
            _theme.Poll(_root, Time.unscaledTime);
        }

        private void OnDisable()
        {
            for (int i = 0; i < _subscriptions.Count; i++) _subscriptions[i].Dispose();
            _subscriptions.Clear();
            ReleaseLock();
            _setupDone = false;
        }

        private void TrySetup()
        {
            if (_document == null) _document = GetComponent<UIDocument>();
            if (_document == null || !Game.IsReady || _document.rootVisualElement == null) return;
            Game.Services.TryResolve(out _controller);
            Game.Services.TryResolve(out _localization);
            _root = _document.rootVisualElement;
            Build(_root);
            _subscriptions.Add(Game.Events.Subscribe<TerminalViewChanged>(OnViewChanged));
            _subscriptions.Add(Game.Events.Subscribe<LanguageChanged>(OnLanguageChanged));
            _setupDone = true;
        }

        private void OnLanguageChanged(LanguageChanged evt)
        {
            if (_controller != null && _controller.Session != null) Render();
        }

        private void OnViewChanged(TerminalViewChanged evt)
        {
            if (!evt.Open || _controller == null || _controller.Session == null)
            {
                SetDisplay(_panel, false);
                ReleaseLock();
                return;
            }
            SetDisplay(_panel, true);
            AcquireLock();
            Render();
        }

        private void Render()
        {
            var session = _controller.Session;
            string language = _localization != null ? _localization.CurrentLanguage : LocalizationTable.English;
            _header.text = session.Definition.Header;
            bool needsLogin = !session.IsLoggedIn;
            SetDisplay(_loginBox, needsLogin);
            _loginVisible = needsLogin;
            SetDisplay(_menuBox, !needsLogin);
            if (needsLogin)
            {
                SetDisplay(_hintLabel, session.ShowHint);
                if (session.ShowHint) _hintLabel.text = Text("ui.story.terminal_hint");
                _statusLabel.text = session.FailedAttempts > 0 ? Text("ui.story.terminal_login_failed") : string.Empty;
                _userField.schedule.Execute(FocusUser);
                return;
            }

            var nodes = session.CurrentNodes;
            for (int i = 0; i < MaxNodes; i++)
            {
                bool visible = i < nodes.Count;
                SetDisplay(_nodeButtons[i], visible);
                if (visible) _nodeButtons[i].text = "[" + (i + 1) + "] " + nodes[i].Label(language);
            }
            var shown = _controller.ShownText;
            SetDisplay(_textLabel, shown != null);
            if (shown != null) _textLabel.text = shown.Text(language);
            switch (_controller.LastResult)
            {
                case TerminalOpenResult.ActionBlocked: _statusLabel.text = Text("ui.story.terminal_blocked"); break;
                case TerminalOpenResult.ActionAlreadyDone: _statusLabel.text = Text("ui.story.terminal_done"); break;
                case TerminalOpenResult.ActionExecuted: _statusLabel.text = Text("ui.story.terminal_executed"); break;
                default: _statusLabel.text = string.Empty; break;
            }
            _backButton.text = Text(session.Depth > 0 ? "ui.story.terminal_back" : "ui.story.terminal_close");
            if (nodes.Count > 0) _nodeButtons[0].schedule.Execute(FocusFirstNode);
        }

        private void FocusUser() => _userField?.Focus();

        private void FocusFirstNode() => _nodeButtons[0]?.Focus();

        private void SubmitLogin()
        {
            if (_controller == null || _controller.Session == null) return;
            _controller.Login(_userField.value, _passwordField.value);
            _passwordField.value = string.Empty;
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                _controller?.Back();
                evt.StopPropagation();
            }
            else if ((evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) && _loginVisible)
            {
                SubmitLogin();
                evt.StopPropagation();
            }
        }

        private void OnCancel(NavigationCancelEvent evt)
        {
            _controller?.Back();
            evt.StopPropagation();
        }

        private string Text(string key) => _localization != null ? _localization.Get(key) : key;

        private void Build(VisualElement root)
        {
            _theme.Reset();
            _panel = new VisualElement { name = "story-terminal" };
            _panel.style.position = Position.Absolute;
            _panel.style.left = Length.Percent(15f);
            _panel.style.right = Length.Percent(15f);
            _panel.style.top = Length.Percent(10f);
            _panel.style.bottom = Length.Percent(10f);
            _panel.style.backgroundColor = ScreenColor;
            _panel.style.paddingTop = 24f;
            _panel.style.paddingBottom = 24f;
            _panel.style.paddingLeft = 32f;
            _panel.style.paddingRight = 32f;
            _panel.RegisterCallback<KeyDownEvent>(OnKeyDown);
            _panel.RegisterCallback<NavigationCancelEvent>(OnCancel);
            SetDisplay(_panel, false);
            _theme.Use(_panel, "hb-terminal", themeOwnsBackground: true);
            root.Add(_panel);

            _header = _theme.Use(CreateLabel(TextColor, 22f), null);
            _header.style.marginBottom = 16f;
            _panel.Add(_header);

            _loginBox = new VisualElement();
            _panel.Add(_loginBox);
            _userField = new TextField { name = "story-terminal-user" };
            _passwordField = new TextField { name = "story-terminal-password", isPasswordField = true };
            _userField.label = "user";
            _passwordField.label = "password";
            _loginBox.Add(_userField);
            _loginBox.Add(_passwordField);
            _loginButton = new Button(SubmitLogin) { text = "> login" };
            _loginBox.Add(_loginButton);
            _hintLabel = _theme.Use(CreateLabel(DimColor, 18f), "hb-text-secondary");
            _theme.Use(_loginButton, "hb-button", themeOwnsBackground: true);
            _loginBox.Add(_hintLabel);

            _menuBox = new VisualElement();
            _panel.Add(_menuBox);
            for (int i = 0; i < MaxNodes; i++)
            {
                int index = i;
                var button = new Button(() => _controller?.OpenNode(index)) { name = "story-terminal-node-" + i };
                button.style.unityTextAlign = TextAnchor.MiddleLeft;
                button.style.color = TextColor;
                button.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                button.style.fontSize = 20f;
                _theme.Use(button, "hb-button", themeOwnsBackground: true);
                _nodeButtons[i] = button;
                _menuBox.Add(button);
            }
            _textLabel = _theme.Use(CreateLabel(TextColor, 19f), null);
            _textLabel.style.marginTop = 12f;
            _menuBox.Add(_textLabel);

            _statusLabel = _theme.Use(CreateLabel(DimColor, 18f), "hb-text-secondary");
            _statusLabel.style.marginTop = 12f;
            _panel.Add(_statusLabel);
            _backButton = new Button(() => _controller?.Back()) { name = "story-terminal-back" };
            _backButton.style.alignSelf = Align.FlexEnd;
            _theme.Use(_backButton, "hb-button", themeOwnsBackground: true);
            _panel.Add(_backButton);
        }

        private static Label CreateLabel(Color color, float size)
        {
            var label = new Label();
            label.style.color = color;
            label.style.fontSize = size;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.UpperLeft;
            return label;
        }

        private static void SetDisplay(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private void AcquireLock()
        {
            if (_lock != null || !Game.IsReady) return;
            if (Game.Services.TryResolve(out IPlayerInputLock inputLock)) _lock = inputLock.Acquire(LockReason);
        }

        private void ReleaseLock()
        {
            _lock?.Dispose();
            _lock = null;
        }
    }
}
