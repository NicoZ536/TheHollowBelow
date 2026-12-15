using System;
using System.Collections.Generic;
using System.IO;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Core.Engine
{
    /// <summary>
    /// Composition root. Runs automatically before the first scene loads (no bootstrap scene needed):
    /// 1. installs logging, 2. registers core services, 3. runs all session installers (ServiceInstallerAttribute),
    /// 4. initializes services, 5. creates the loop driver. See ARCHITECTURE.md §4.
    /// Define HOLLOW_DISABLE_AUTO_BOOTSTRAP to boot manually (custom test harnesses call <see cref="Boot"/>).
    /// </summary>
    public static class GameBootstrap
    {
        private static ServiceRegistry _registry;
        private static GameObject _runtimeRoot;
        private static System.IDisposable _timeScaleSubscription;

        public static bool IsBooted => _registry != null;

        // Reset statics when "Enter Play Mode Options" disables domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _registry = null;
            _runtimeRoot = null;
            _timeScaleSubscription = null;
            Game.Clear();
        }

#if !HOLLOW_DISABLE_AUTO_BOOTSTRAP
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBoot()
        {
            Boot();
        }
#endif

        /// <summary>Creates the service graph. No-op if already booted.</summary>
        public static void Boot()
        {
            if (IsBooted)
            {
                return;
            }

            Log.SetSink(new UnityLogSink());
            Log.MinimumLevel = Debug.isDebugBuild ? LogLevel.Debug : LogLevel.Info;

            var registry = new ServiceRegistry();
            var eventBus = new EventBus();
            var scheduler = new TickScheduler();
            string dataPath = Application.persistentDataPath;

            registry.Register<IEventBus>(eventBus);
            _timeScaleSubscription = eventBus.Subscribe<GameStateChanged>(OnGameStateChanged);
            registry.Register<ITickScheduler>(scheduler);
            registry.Register<IGameStateService>(new GameStateMachine(eventBus));
            registry.Register<ISaveService>(new SaveService(new FileSaveStorage(Path.Combine(dataPath, "saves")), eventBus, Application.version));

            var settings = new SettingsService(new FileSaveStorage(Path.Combine(dataPath, "config")), eventBus);
            settings.LoadFromDisk();
            registry.Register<ISettingsService>(settings);

            _registry = registry;
            Game.Set(registry, eventBus);

            var context = new InstallContext(eventBus, dataPath, Application.isBatchMode);
            IReadOnlyList<IServiceInstaller> installers = InstallerDiscovery.Discover(AppDomain.CurrentDomain.GetAssemblies());
            foreach (IServiceInstaller installer in installers)
            {
                try
                {
                    installer.Install(registry, context);
                }
                catch (Exception exception)
                {
                    Log.Exception(LogChannels.Services, exception, "Installer " + installer.GetType().FullName + " failed.");
                }
            }

            int failures = registry.InitializeAll();
            Log.Info(LogChannels.Core, "Boot complete: " + installers.Count + " installer(s), " + failures + " initialization failure(s).");

            _runtimeRoot = new GameObject("[HollowBelow.Runtime]");
            UnityEngine.Object.DontDestroyOnLoad(_runtimeRoot);
            _runtimeRoot.AddComponent<GameLoopDriver>().Bind(scheduler);
        }

        // Single owner of Time.timeScale (TimeScalePolicy, issue #134).
        private static void OnGameStateChanged(GameStateChanged change)
        {
            Time.timeScale = TimeScalePolicy.For(change.Current);
        }

        /// <summary>Disposes all services (reverse order). Called on application quit and by test harnesses.</summary>
        public static void Shutdown()
        {
            if (!IsBooted)
            {
                return;
            }

            if (_registry.TryResolve(out ISettingsService settings))
            {
                settings.SaveToDisk();
            }

            _timeScaleSubscription?.Dispose();
            _timeScaleSubscription = null;
            Time.timeScale = 1f;
            _registry.DisposeAll();
            _registry = null;
            Game.Clear();

            if (_runtimeRoot != null)
            {
                UnityEngine.Object.Destroy(_runtimeRoot);
                _runtimeRoot = null;
            }
        }
    }
}
