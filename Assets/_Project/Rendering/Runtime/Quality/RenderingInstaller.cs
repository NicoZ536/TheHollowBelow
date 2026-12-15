using HollowBelow.Contracts.Rendering;
using HollowBelow.Core.Services;

[assembly: ServiceInstaller(typeof(HollowBelow.Rendering.RenderingInstaller), ServiceInstallOrder.Rendering)]

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Registers the rendering services (ARCHITECTURE §4). Wiring happens in <see cref="QualityService.Initialize"/>.
    /// The concrete <see cref="QualityService"/> is registered too, for the calibration benchmark, the debug overlay and
    /// the options UI of this session (extended API: profile, adaptive state, "target unreachable").
    /// </summary>
    public sealed class RenderingInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            var quality = new QualityService(registry, context.IsHeadless);
            registry.Register<IQualityService>(quality);
            registry.Register(quality);
            // Receiver of PerceptionDistortionRequested / CouplingChanged (R-05). Concrete type only: no contract API.
            registry.Register(new PerceptionEffectsService(registry, context.IsHeadless));
        }
    }
}
