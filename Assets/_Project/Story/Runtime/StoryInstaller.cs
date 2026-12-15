using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Services;
using HollowBelow.Story;

[assembly: ServiceInstaller(typeof(StoryInstaller), ServiceInstallOrder.Story)]

namespace HollowBelow.Story
{
    /// <summary>
    /// Registers the Story services (ARCHITECTURE §4.3, band 400). Registration only; wiring happens in Initialize
    /// (registration order = initialization order: content → state → localization → archive → player → director → overlay).
    /// Contracts: <see cref="IStoryState"/>, <see cref="ILocalizationService"/>. Story-internal concrete services:
    /// <see cref="StoryContentService"/>, <see cref="StoryStateService"/>, <see cref="LocalizationService"/>,
    /// <see cref="DocumentArchive"/>, <see cref="SequencePlayer"/>, <see cref="StoryDirector"/>.
    /// </summary>
    public sealed class StoryInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            var content = new StoryContentService();
            registry.Register(content);

            var state = new StoryStateService(registry, context.EventBus);
            registry.Register<IStoryState>(state);
            registry.Register(state);

            var localization = new LocalizationService(registry, context.EventBus);
            registry.Register<ILocalizationService>(localization);
            registry.Register(localization);

            registry.Register(new DocumentArchive(registry));
            registry.Register(new SequencePlayer(registry, context.EventBus));
            registry.Register(new StoryDirector(registry, context.EventBus));

            // Last: the overlay resolves the services above when it is instantiated.
            registry.Register(new StoryOverlayHost(context.IsHeadless));
        }
    }
}
