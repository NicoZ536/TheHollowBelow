// THE HOLLOW BELOW - PlayMode test support (Owner: qa-integration, Q-01). Not executed in a Unity editor yet.
//
// Usage in a PlayMode test:
//   [SetUp]    public void SetUp() => GameTestHost.Boot();
//   [TearDown] public void TearDown() => GameTestHost.Shutdown();
//   using (GameTestHost.Replace<IPerformanceMonitor>(new FakePerformanceMonitor())) { ... }
//
// Boot runs the real composition root (GameBootstrap: core services + every [ServiceInstaller]).
// Replace swaps one contract for a fake from HollowBelow.Contracts.Testing and restores the original on Dispose.
using System;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Services;

namespace HollowBelow.QA.Tests
{
    public static class GameTestHost
    {
        /// <summary>Boots the real game services (no-op if already booted, e.g. by AutoBoot).</summary>
        public static IServiceRegistry Boot()
        {
            GameBootstrap.Boot();
            if (!Game.IsReady) throw new InvalidOperationException("GameBootstrap.Boot() did not make Game ready");
            return Game.Services;
        }

        /// <summary>Disposes all services so the next test starts clean.</summary>
        public static void Shutdown() => GameBootstrap.Shutdown();

        /// <summary>Replaces the registered implementation of <typeparamref name="TService"/> with <paramref name="fake"/>.</summary>
        public static IDisposable Replace<TService>(TService fake) where TService : class
        {
            if (fake == null) throw new ArgumentNullException(nameof(fake));
            IServiceRegistry services = Boot();
            services.TryResolve(out TService original);
            if (original != null) services.Unregister(original);
            services.Register(fake);
            return new Restore<TService>(services, fake, original);
        }

        private sealed class Restore<TService> : IDisposable where TService : class
        {
            private readonly IServiceRegistry _services;
            private readonly TService _fake;
            private readonly TService _original;
            private bool _done;

            public Restore(IServiceRegistry services, TService fake, TService original)
            {
                _services = services;
                _fake = fake;
                _original = original;
            }

            public void Dispose()
            {
                if (_done || !Game.IsReady || !ReferenceEquals(_services, Game.Services)) return;
                _done = true;
                _services.Unregister(_fake);
                if (_original != null) _services.Register(_original);
            }
        }
    }
}
