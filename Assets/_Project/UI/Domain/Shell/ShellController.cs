using System;
using HollowBelow.Core.Flow;

namespace HollowBelow.UI.Domain
{
    /// <summary>
    /// Port onto <c>Contracts.Flow.ISessionFlow</c> (lead). The UI domain may only reference Core, so the runtime wraps the
    /// contract in a one-line adapter (<c>UI.SessionFlowPort</c>). Saves are never loaded directly by the UI (R-10).
    /// </summary>
    public interface IShellFlowPort
    {
        bool IsBusy { get; }
        bool StartNewGame();
        bool LoadSlot(string slotId);
        string FindContinueSlot();
        void ReturnToMainMenu();
    }

    /// <summary>
    /// Executes <see cref="ShellIntent"/>s (R-06/R-10): pause/resume through <see cref="IGameStateService"/>, new game,
    /// continue, load and return-to-menu exclusively through the session flow port, quit through a callback. Tracks the
    /// error hint shown after a refused request or a <c>SessionFlowFailed</c> event.
    /// </summary>
    public sealed class ShellController
    {
        readonly ShellNavigator m_Navigator;
        readonly IGameStateService m_State;
        readonly IShellFlowPort m_Flow;
        readonly Action m_Quit;

        public ShellController(ShellNavigator navigator, IGameStateService state, IShellFlowPort flow, Action quit)
        {
            m_Navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            m_State = state ?? throw new ArgumentNullException(nameof(state));
            m_Flow = flow;
            m_Quit = quit;
        }

        public ShellNavigator Navigator => m_Navigator;
        public bool FlowAvailable => m_Flow != null;
        public bool FlowBusy => m_Flow != null && m_Flow.IsBusy;

        /// <summary>Show the localized "could not load" hint (ui.shell.error.flow_failed) in the main menu.</summary>
        public bool FlowError { get; private set; }

        public string ContinueSlot => m_Flow?.FindContinueSlot();

        /// <summary>Called for <c>Contracts.Flow.SessionFlowFailed</c>; the flow has already returned to the main menu.</summary>
        public void OnFlowFailed() => FlowError = true;

        public void ClearError() => FlowError = false;

        /// <summary>Runs a menu action: clears the old hint, asks the navigator, executes the resulting intent.</summary>
        public void Run(Func<ShellNavigator, ShellIntent> action)
        {
            FlowError = false;
            Execute(action(m_Navigator));
        }

        public void Execute(ShellIntent intent)
        {
            switch (intent.Kind)
            {
                case ShellIntentKind.Pause:
                    m_State.TryTransition(GameState.Paused);
                    break;
                case ShellIntentKind.Resume:
                    var target = m_State.Previous == GameState.Cutscene ? GameState.Cutscene : GameState.Playing;
                    if (!m_State.TryTransition(target)) m_State.TryTransition(GameState.Playing);
                    break;
                case ShellIntentKind.StartNewGame:
                    if (m_Flow == null || m_Flow.IsBusy || !m_Flow.StartNewGame()) FlowError = true;
                    break;
                case ShellIntentKind.LoadSlot:
                    if (m_Flow == null || m_Flow.IsBusy || !m_Flow.LoadSlot(intent.SlotId)) FlowError = true;
                    break;
                case ShellIntentKind.ReturnToMainMenu:
                    m_Flow?.ReturnToMainMenu();
                    break;
                case ShellIntentKind.Quit:
                    m_Quit?.Invoke();
                    break;
            }
        }
    }
}
