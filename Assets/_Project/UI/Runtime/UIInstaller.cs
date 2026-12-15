using HollowBelow.Core.Services;

[assembly: ServiceInstaller(typeof(HollowBelow.UI.UIInstaller), ServiceInstallOrder.UI)]

namespace HollowBelow.UI
{
    /// <summary>Registers the UI services of rendering-performance (ARCHITECTURE §4).</summary>
    public sealed class UIInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            registry.Register(new UiThemeService(registry));
            // Menu shell (R-06). Concrete type only: other sessions use ISessionFlow/settings, never the shell.
            registry.Register(new UiShellService(registry, context.IsHeadless));
        }
    }
}
