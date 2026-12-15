using System.Collections.Generic;
using HollowBelow.Core.Flow;

namespace HollowBelow.UI.Domain
{
    public enum ShellScreen
    {
        /// <summary>No menu (gameplay, cutscene).</summary>
        None = 0,
        /// <summary>Content and photosensitivity warning before the main menu.</summary>
        Warning = 1,
        MainMenu = 2,
        Pause = 3,
        Options = 4,
        Load = 5,
        Confirm = 6,
        /// <summary>Loading indicator while the session flow is busy.</summary>
        Busy = 7
    }

    public enum ShellIntentKind
    {
        None = 0,
        StartNewGame = 1,
        LoadSlot = 2,
        Pause = 3,
        Resume = 4,
        ReturnToMainMenu = 5,
        Quit = 6
    }

    /// <summary>What the runtime has to do after a menu action (calls into ISessionFlow / IGameStateService).</summary>
    public readonly struct ShellIntent
    {
        public ShellIntent(ShellIntentKind kind, string slotId = null)
        {
            Kind = kind;
            SlotId = slotId;
        }

        public ShellIntentKind Kind { get; }
        public string SlotId { get; }
        public static ShellIntent None => default;
    }

    public enum ConfirmAction
    {
        None = 0,
        NewGameOverSaves = 1,
        ReturnToMainMenu = 2,
        Quit = 3,
        LoadFromPause = 4
    }

    /// <summary>
    /// Menu flow of the UI shell (R-06), engine-free. Screens are a stack on top of a base screen that follows the
    /// game state (MainMenu → main menu, Paused → pause menu, Playing/Cutscene → none, Loading → busy). Actions return
    /// <see cref="ShellIntent"/>s; destructive ones go through a confirmation first.
    /// </summary>
    public sealed class ShellNavigator
    {
        readonly List<ShellScreen> m_Stack = new List<ShellScreen>(4);
        bool m_WarningPending;
        GameState m_State = GameState.Boot;
        ConfirmAction m_Confirm;
        string m_ConfirmSlot;

        public ShellNavigator(bool showWarning)
        {
            m_WarningPending = showWarning;
        }

        public ShellScreen Current => m_Stack.Count > 0 ? m_Stack[m_Stack.Count - 1] : Base;
        public ConfirmAction PendingConfirm => m_Confirm;
        public GameState State => m_State;
        public bool WarningPending => m_WarningPending;

        /// <summary>Whether a menu covers the game (input lock + cursor for the runtime).</summary>
        public bool IsMenuOpen => Current != ShellScreen.None;

        ShellScreen Base
        {
            get
            {
                switch (m_State)
                {
                    case GameState.Boot:
                    case GameState.MainMenu: return m_WarningPending ? ShellScreen.Warning : ShellScreen.MainMenu;
                    case GameState.Paused: return ShellScreen.Pause;
                    case GameState.Loading: return ShellScreen.Busy;
                    default: return ShellScreen.None; // Playing, Cutscene, GameOver, Benchmark
                }
            }
        }

        /// <summary>Feed every GameStateChanged. Overlays are closed when the base screen changes.</summary>
        public void OnGameState(GameState state)
        {
            var before = Base;
            m_State = state;
            if (Base != before)
            {
                m_Stack.Clear();
                m_Confirm = ConfirmAction.None;
            }
        }

        public void AcknowledgeWarning()
        {
            if (!m_WarningPending) return;
            m_WarningPending = false;
        }

        public void OpenOptions() => Push(ShellScreen.Options);

        public void OpenLoad() => Push(ShellScreen.Load);

        void Push(ShellScreen screen)
        {
            if (Base != ShellScreen.MainMenu && Base != ShellScreen.Pause) return;
            if (Current == screen) return;
            m_Stack.Add(screen);
        }

        /// <summary>Cancel/Back (Esc, gamepad B). On the bare pause menu this resumes the game.</summary>
        public ShellIntent Back()
        {
            if (Current == ShellScreen.Confirm)
            {
                CancelConfirm();
                return ShellIntent.None;
            }
            if (m_Stack.Count > 0)
            {
                m_Stack.RemoveAt(m_Stack.Count - 1);
                return ShellIntent.None;
            }
            return Base == ShellScreen.Pause ? new ShellIntent(ShellIntentKind.Resume) : ShellIntent.None;
        }

        /// <summary>Pause button (Esc / Start) during play; inside menus it behaves like Back.</summary>
        public ShellIntent PauseButton()
        {
            if (m_State == GameState.Playing && Current == ShellScreen.None) return new ShellIntent(ShellIntentKind.Pause);
            if (Base == ShellScreen.Pause || m_Stack.Count > 0) return Back();
            return ShellIntent.None;
        }

        // ------------------------------------------------------------ main menu

        public ShellIntent Continue(string continueSlot) =>
            Base == ShellScreen.MainMenu && !string.IsNullOrEmpty(continueSlot) ? new ShellIntent(ShellIntentKind.LoadSlot, continueSlot) : ShellIntent.None;

        /// <summary>New game; asks first when saves exist (autosave/checkpoint will be overwritten while playing).</summary>
        public ShellIntent NewGame(bool savesExist)
        {
            if (Base != ShellScreen.MainMenu) return ShellIntent.None;
            if (savesExist) return AskConfirm(ConfirmAction.NewGameOverSaves, null);
            return new ShellIntent(ShellIntentKind.StartNewGame);
        }

        /// <summary>Loads a slot from the load screen; from the pause menu unsaved progress is lost, so it asks first.</summary>
        public ShellIntent LoadSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId) || Current != ShellScreen.Load) return ShellIntent.None;
            if (Base == ShellScreen.Pause) return AskConfirm(ConfirmAction.LoadFromPause, slotId);
            return new ShellIntent(ShellIntentKind.LoadSlot, slotId);
        }

        public ShellIntent Resume() => Base == ShellScreen.Pause ? new ShellIntent(ShellIntentKind.Resume) : ShellIntent.None;

        public ShellIntent ReturnToMainMenu() =>
            Base == ShellScreen.Pause ? AskConfirm(ConfirmAction.ReturnToMainMenu, null) : ShellIntent.None;

        public ShellIntent Quit() =>
            Base == ShellScreen.MainMenu || Base == ShellScreen.Pause ? AskConfirm(ConfirmAction.Quit, null) : ShellIntent.None;

        // ------------------------------------------------------------ confirmation

        ShellIntent AskConfirm(ConfirmAction action, string slot)
        {
            m_Confirm = action;
            m_ConfirmSlot = slot;
            if (Current != ShellScreen.Confirm) m_Stack.Add(ShellScreen.Confirm);
            return ShellIntent.None;
        }

        public ShellIntent Confirm()
        {
            if (Current != ShellScreen.Confirm) return ShellIntent.None;
            var action = m_Confirm;
            string slot = m_ConfirmSlot;
            CancelConfirm();
            switch (action)
            {
                case ConfirmAction.NewGameOverSaves: return new ShellIntent(ShellIntentKind.StartNewGame);
                case ConfirmAction.ReturnToMainMenu: return new ShellIntent(ShellIntentKind.ReturnToMainMenu);
                case ConfirmAction.Quit: return new ShellIntent(ShellIntentKind.Quit);
                case ConfirmAction.LoadFromPause: return new ShellIntent(ShellIntentKind.LoadSlot, slot);
                default: return ShellIntent.None;
            }
        }

        public void CancelConfirm()
        {
            if (Current == ShellScreen.Confirm) m_Stack.RemoveAt(m_Stack.Count - 1);
            m_Confirm = ConfirmAction.None;
            m_ConfirmSlot = null;
        }
    }
}
