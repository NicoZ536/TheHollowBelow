using HollowBelow.Core.Events;
using HollowBelow.Core.Services;

namespace HollowBelow.Core.Engine
{
    /// <summary>
    /// The only global access point: the composition root created by <see cref="GameBootstrap"/>.
    /// Use it in MonoBehaviour Awake/OnEnable to resolve and cache dependencies. Never call it per frame.
    /// Plain C# systems receive dependencies through their constructor instead.
    /// </summary>
    public static class Game
    {
        public static IServiceRegistry Services { get; private set; }

        public static IEventBus Events { get; private set; }

        public static bool IsReady => Services != null;

        internal static void Set(IServiceRegistry services, IEventBus events)
        {
            Services = services;
            Events = events;
        }

        internal static void Clear()
        {
            Services = null;
            Events = null;
        }
    }
}
