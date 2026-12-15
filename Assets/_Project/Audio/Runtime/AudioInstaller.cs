using HollowBelow.Audio;
using HollowBelow.Contracts.Audio;
using HollowBelow.Core.Services;

[assembly: ServiceInstaller(typeof(AudioInstaller), ServiceInstallOrder.Audio)]

namespace HollowBelow.Audio
{
    /// <summary>Registers the audio services (ARCHITECTURE §4). Cross-wiring happens in Initialize().</summary>
    public sealed class AudioInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            var cues = new AudioCueService(registry, context.EventBus);
            registry.Register<IAudioCueService>(cues);
            registry.Register(cues);
            var ambience = new AmbienceDirector(registry, context.EventBus, cues);
            registry.Register(ambience);
            registry.Register(new MusicDirector(registry, context.EventBus, cues, ambience));
            registry.Register(new HorrorDirectorService(registry, context.EventBus, cues, ambience));
        }
    }
}
