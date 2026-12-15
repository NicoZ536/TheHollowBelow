using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using HollowBelow.UI.Domain;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HollowBelow.UI
{
    /// <summary>
    /// UI shell (R-06, docs/systems/ui.md §5): content/photosensitivity warning, main menu, pause menu, options generated
    /// from <see cref="SettingKeys.All"/>, load list, confirmations and a loading indicator. Menu logic lives in the
    /// engine-free <see cref="ShellNavigator"/>; this class wires it to the game state, <see cref="ISessionFlow"/>
    /// (lead), <see cref="ISaveService"/>, settings, localization, the player input lock, cursor and time scale.
    /// Per frame it only polls the pause/back buttons (no allocations).
    /// </summary>
    public sealed class UiShellService : IInitializable, ITickable, IDisposable
    {
        const string Channel = "UI.Shell";

        readonly IServiceRegistry m_Registry;
        readonly bool m_Headless;
        readonly ShellNavigator m_Navigator = new ShellNavigator(showWarning: true);
        readonly List<IDisposable> m_Subscriptions = new List<IDisposable>();

        ISettingsService m_Settings;
        IGameStateService m_State;
        ISessionFlow m_Flow;
        ISaveService m_Saves;
        ILocalizationService m_Localization;
        IPlayerInputLock m_InputLock;
        IDisposable m_Lock;
        IDisposable m_Tick;
        UiShellView m_View;
        List<OptionDescriptor> m_Options;

        bool m_MenuWasOpen;
        bool m_CursorCaptured;
        bool m_PrevCursorVisible;
        CursorLockMode m_PrevCursorLock;
        float m_TimeScaleBeforePause = 1f;
        bool m_TimeFrozen;
        bool m_ShowFlowError;

        public UiShellService(IServiceRegistry registry, bool headless)
        {
            m_Registry = registry;
            m_Headless = headless;
        }

        public ShellNavigator Navigator => m_Navigator;

        public void Initialize()
        {
            m_Settings = m_Registry.Resolve<ISettingsService>();
            m_State = m_Registry.Resolve<IGameStateService>();
            m_Registry.TryResolve(out m_Flow);
            m_Registry.TryResolve(out m_Saves);
            m_Registry.TryResolve(out m_Localization);
            m_Registry.TryResolve(out m_InputLock);
            if (m_Flow == null) Log.Warning(Channel, "ISessionFlow not registered – new game/continue/load are disabled.");

            m_Options = OptionsCatalog.Build(SettingInputs());

            var events = m_Registry.Resolve<IEventBus>();
            m_Subscriptions.Add(events.Subscribe<GameStateChanged>(OnGameState));
            m_Subscriptions.Add(events.Subscribe<SessionFlowFailed>(OnFlowFailed));
            m_Subscriptions.Add(events.Subscribe<LanguageChanged>(OnLanguageChanged));
            m_Navigator.OnGameState(m_State.Current);

            if (!m_Headless)
            {
                m_View = new UiShellView(this);
                m_View.Create(m_Registry);
            }
            m_Tick = m_Registry.Resolve<ITickScheduler>().Register(this, TickPhase.Update, -50);
            Refresh();
        }

        public void Dispose()
        {
            foreach (var s in m_Subscriptions) s.Dispose();
            m_Subscriptions.Clear();
            m_Tick?.Dispose();
            m_Lock?.Dispose();
            m_Lock = null;
            UnfreezeTime();
            m_View?.Destroy();
        }

        static List<SettingInput> SettingInputs()
        {
            var list = new List<SettingInput>(SettingKeys.All.Count);
            foreach (var d in SettingKeys.All)
                list.Add(new SettingInput { key = d.Key, kind = (int)d.Kind, defaultNumber = d.DefaultNumber, min = d.Min, max = d.Max, defaultString = d.DefaultString });
            return list;
        }

        // ------------------------------------------------------------ per frame: pause/back buttons only

        public void Tick(float deltaTime)
        {
            bool pause = false, back = false;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) pause = true;
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.startButton.wasPressedThisFrame) pause = true;
                if (pad.buttonEast.wasPressedThisFrame) back = true;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7)) pause = true;
            if (Input.GetKeyDown(KeyCode.JoystickButton1)) back = true;
#endif
            if (pause) Execute(m_Navigator.PauseButton());
            else if (back && m_Navigator.IsMenuOpen) Execute(m_Navigator.Back());
            else return;
            Refresh();
        }

        // ------------------------------------------------------------ events

        void OnGameState(GameStateChanged e)
        {
            if (e.Current == GameState.Paused) FreezeTime();
            else if (e.Previous == GameState.Paused) UnfreezeTime();
            m_Navigator.OnGameState(e.Current);
            Refresh();
        }

        void OnFlowFailed(SessionFlowFailed e)
        {
            Log.Warning(Channel, "Session flow failed: " + e.Reason + " (slot '" + e.SlotId + "')");
            m_ShowFlowError = true;
            Refresh();
        }

        void OnLanguageChanged(LanguageChanged e) => Refresh();

        // ------------------------------------------------------------ actions (called by the view)

        internal void AcknowledgeWarning(bool openAccessibility)
        {
            m_Navigator.AcknowledgeWarning();
            if (openAccessibility)
            {
                m_Navigator.OpenOptions();
                m_View?.SelectPage(OptionPage.Accessibility);
            }
            Refresh();
        }

        internal void Do(Func<ShellNavigator, ShellIntent> action)
        {
            m_ShowFlowError = false;
            Execute(action(m_Navigator));
            Refresh();
        }

        internal void Do(Action<ShellNavigator> action)
        {
            action(m_Navigator);
            Refresh();
        }

        void Execute(ShellIntent intent)
        {
            switch (intent.Kind)
            {
                case ShellIntentKind.Pause:
                    m_State.TryTransition(GameState.Paused);
                    break;
                case ShellIntentKind.Resume:
                    if (!m_State.TryTransition(m_State.Previous == GameState.Cutscene ? GameState.Cutscene : GameState.Playing))
                        m_State.TryTransition(GameState.Playing);
                    break;
                case ShellIntentKind.StartNewGame:
                    if (m_Flow == null || !m_Flow.StartNewGame()) m_ShowFlowError = true;
                    break;
                case ShellIntentKind.LoadSlot:
                    if (m_Flow == null || !m_Flow.LoadSlot(intent.SlotId)) m_ShowFlowError = true;
                    break;
                case ShellIntentKind.ReturnToMainMenu:
                    m_Flow?.ReturnToMainMenu();
                    break;
                case ShellIntentKind.Quit:
                    m_Settings.SaveToDisk();
                    Log.Info(Channel, "Quit requested");
                    Application.Quit();
                    break;
            }
        }

        // ------------------------------------------------------------ data for the view

        internal IReadOnlyList<OptionDescriptor> Options => m_Options;
        internal bool ShowFlowError => m_ShowFlowError;
        internal bool FlowBusy => m_Flow != null && m_Flow.IsBusy;
        internal bool FlowAvailable => m_Flow != null;

        internal string ContinueSlot => m_Flow?.FindContinueSlot();

        internal bool SavesExist
        {
            get
            {
                if (m_Saves == null) return false;
                var ids = m_Saves.GetSlotIds();
                return ids != null && ids.Count > 0;
            }
        }

        internal List<SaveSlotInfo> SaveSlots()
        {
            var result = new List<SaveSlotInfo>();
            if (m_Saves == null) return result;
            var ids = m_Saves.GetSlotIds();
            if (ids == null) return result;
            foreach (var id in ids)
                if (m_Saves.TryGetSlotInfo(id, out var info)) result.Add(info);
            result.Sort((a, b) => string.CompareOrdinal(b.SavedAtUtc, a.SavedAtUtc)); // ISO-8601: newest first
            return result;
        }

        internal string Language => m_Localization?.CurrentLanguage ?? m_Settings.GetString(SettingKeys.Language, "de");

        internal string T(string key)
        {
            if (m_Localization != null && m_Localization.TryGet(key, out string value) && !string.IsNullOrEmpty(value)) return value;
            return UiShellStrings.Fallback(key, Language) ?? UiShellStrings.Humanize(key);
        }

        internal float ReadNumber(OptionDescriptor o)
        {
            switch (o.Kind)
            {
                case SettingInput.KindBool: return m_Settings.GetBool(o.Key, o.DefaultNumber > 0.5f) ? 1f : 0f;
                case SettingInput.KindInt: return m_Settings.GetInt(o.Key, (int)o.DefaultNumber);
                case SettingInput.KindFloat: return m_Settings.GetFloat(o.Key, o.DefaultNumber);
                default: return 0f;
            }
        }

        internal string ReadString(OptionDescriptor o) => m_Settings.GetString(o.Key, o.DefaultString);

        internal bool ReadBool(string key)
        {
            float def = SettingKeys.TryGet(key, out var d) ? d.DefaultNumber : 0f;
            return m_Settings.GetBool(key, def > 0.5f);
        }

        internal void Write(OptionDescriptor o, float number, string text)
        {
            switch (o.Kind)
            {
                case SettingInput.KindBool: m_Settings.SetBool(o.Key, number > 0.5f); break;
                case SettingInput.KindInt: m_Settings.SetInt(o.Key, (int)Math.Round(o.Normalize(number))); break;
                case SettingInput.KindFloat: m_Settings.SetFloat(o.Key, o.Normalize(number)); break;
                default:
                    m_Settings.SetString(o.Key, text ?? string.Empty);
                    if (o.Key == SettingKeys.Language) m_Localization?.SetLanguage(text);
                    break;
            }
        }

        internal void ResetPage(OptionPage page)
        {
            foreach (var o in m_Options)
                if (o.Page == page && o.Control != OptionControl.Action) m_Settings.ResetToDefault(o.Key);
            m_Settings.SaveToDisk();
        }

        internal void SaveSettings() => m_Settings.SaveToDisk();

        // ------------------------------------------------------------ presentation side effects

        void Refresh()
        {
            ApplyMenuSideEffects();
            m_View?.Show(m_Navigator.Current);
        }

        void ApplyMenuSideEffects()
        {
            bool open = m_Navigator.IsMenuOpen;
            bool inSession = m_Navigator.State == GameState.Paused || m_Navigator.State == GameState.Playing || m_Navigator.State == GameState.Cutscene;
            if (open && inSession && m_InputLock != null && m_Lock == null) m_Lock = m_InputLock.Acquire("ui.shell");
            if ((!open || !inSession) && m_Lock != null) { m_Lock.Dispose(); m_Lock = null; }

            if (m_Headless || open == m_MenuWasOpen) return;
            m_MenuWasOpen = open;
            if (open)
            {
                m_PrevCursorVisible = Cursor.visible;
                m_PrevCursorLock = Cursor.lockState;
                m_CursorCaptured = true;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            else if (m_CursorCaptured)
            {
                Cursor.visible = m_PrevCursorVisible;
                Cursor.lockState = m_PrevCursorLock;
                m_CursorCaptured = false;
                m_Settings.SaveToDisk();
            }
        }

        void FreezeTime()
        {
            if (m_TimeFrozen) return;
            m_TimeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            m_TimeFrozen = true;
        }

        void UnfreezeTime()
        {
            if (!m_TimeFrozen) return;
            Time.timeScale = m_TimeScaleBeforePause;
            m_TimeFrozen = false;
        }
    }
}
