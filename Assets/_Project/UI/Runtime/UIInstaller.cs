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
        }
    }
}
