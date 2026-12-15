using HollowBelow.Contracts.Flow;
using HollowBelow.UI.Domain;

namespace HollowBelow.UI
{
    /// <summary>Adapter: the lead's <see cref="ISessionFlow"/> as the UI domain's <see cref="IShellFlowPort"/> (R-10).</summary>
    public sealed class SessionFlowPort : IShellFlowPort
    {
        readonly ISessionFlow m_Flow;

        public SessionFlowPort(ISessionFlow flow) => m_Flow = flow;

        public bool IsBusy => m_Flow.IsBusy;
        public bool StartNewGame() => m_Flow.StartNewGame();
        public bool LoadSlot(string slotId) => m_Flow.LoadSlot(slotId);
        public string FindContinueSlot() => m_Flow.FindContinueSlot();
        public void ReturnToMainMenu() => m_Flow.ReturnToMainMenu();
    }
}
