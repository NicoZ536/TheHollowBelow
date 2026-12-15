using HollowBelow.Contracts.Flow;
using HollowBelow.Core.Services;
using HollowBelow.Flow;

[assembly: ServiceInstaller(typeof(FlowInstaller), ServiceInstallOrder.UI + 50)]

namespace HollowBelow.Flow
{
    /// <summary>Registers the session flow. Runs after all session installers; dependencies are resolved in Initialize.</summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class FlowInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            registry.Register<ISessionFlow>(new SessionFlowService(registry, context.EventBus));
        }
    }
}
