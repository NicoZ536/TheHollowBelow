using HollowBelow.Contracts.Performance;
using HollowBelow.Core.Services;

[assembly: ServiceInstaller(typeof(HollowBelow.Performance.PerformanceInstaller), ServiceInstallOrder.Performance)]

namespace HollowBelow.Performance
{
    /// <summary>Registers <see cref="IPerformanceMonitor"/> (ARCHITECTURE §4, §10.15).</summary>
    public sealed class PerformanceInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            var monitor = new PerformanceMonitor(registry);
            registry.Register<IPerformanceMonitor>(monitor);
            registry.Register(monitor);
        }
    }
}
