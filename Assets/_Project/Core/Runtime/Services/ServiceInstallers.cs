using System;
using System.Collections.Generic;
using System.Reflection;
using HollowBelow.Core.Logging;

namespace HollowBelow.Core.Services
{
    /// <summary>
    /// Registers the services of one assembly/system. Every session provides exactly one installer per runtime assembly
    /// that offers services, declared with <see cref="ServiceInstallerAttribute"/> at assembly level:
    /// <code>[assembly: ServiceInstaller(typeof(GameplayInstaller), ServiceInstallOrder.Gameplay)]</code>
    /// Installers only register; cross-service wiring happens in <see cref="IInitializable.Initialize"/>.
    /// </summary>
    public interface IServiceInstaller
    {
        void Install(IServiceRegistry registry, InstallContext context);
    }

    /// <summary>Shared objects every installer may use while registering.</summary>
    public sealed class InstallContext
    {
        public InstallContext(Events.IEventBus eventBus, string persistentDataPath, bool isHeadless)
        {
            EventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            PersistentDataPath = persistentDataPath ?? string.Empty;
            IsHeadless = isHeadless;
        }

        public Events.IEventBus EventBus { get; }

        /// <summary>Writable per-user directory (Application.persistentDataPath in the player).</summary>
        public string PersistentDataPath { get; }

        /// <summary>True in batchmode/CI runs (no graphics device, benchmarks/tests may skip visuals).</summary>
        public bool IsHeadless { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class ServiceInstallerAttribute : Attribute
    {
        public ServiceInstallerAttribute(Type installerType, int order)
        {
            InstallerType = installerType;
            Order = order;
        }

        public Type InstallerType { get; }

        public int Order { get; }
    }

    /// <summary>Order bands for installers (ARCHITECTURE.md §4.3). Lower runs first.</summary>
    public static class ServiceInstallOrder
    {
        public const int Core = 0;
        public const int Rendering = 100;
        public const int Performance = 150;
        public const int World = 200;
        public const int Gameplay = 300;
        public const int AI = 350;
        public const int Story = 400;
        public const int Audio = 450;
        public const int UI = 500;
        public const int QA = 900;
    }

    /// <summary>Finds and instantiates installers declared via <see cref="ServiceInstallerAttribute"/>.</summary>
    public static class InstallerDiscovery
    {
        /// <summary>Assemblies whose simple name starts with this prefix are scanned.</summary>
        public const string AssemblyPrefix = "HollowBelow.";

        public static IReadOnlyList<IServiceInstaller> Discover(IEnumerable<Assembly> assemblies)
        {
            if (assemblies == null)
            {
                throw new ArgumentNullException(nameof(assemblies));
            }

            var declarations = new List<(string AssemblyName, ServiceInstallerAttribute Attribute)>();
            foreach (Assembly assembly in assemblies)
            {
                if (assembly == null)
                {
                    continue;
                }

                string name = assembly.GetName().Name ?? string.Empty;
                if (!name.StartsWith(AssemblyPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (ServiceInstallerAttribute attribute in assembly.GetCustomAttributes<ServiceInstallerAttribute>())
                {
                    declarations.Add((name, attribute));
                }
            }

            return CreateInstallers(declarations);
        }

        /// <summary>
        /// Validates, de-duplicates, sorts (order band, then full type name) and instantiates installer declarations.
        /// Separated from assembly scanning so it can be unit tested without assembly-level attributes.
        /// </summary>
        public static IReadOnlyList<IServiceInstaller> CreateInstallers(IEnumerable<(string AssemblyName, ServiceInstallerAttribute Attribute)> declarations)
        {
            var found = new List<(int Order, string Name, Type Type)>();
            var seen = new HashSet<Type>();
            foreach (var (assemblyName, attribute) in declarations)
            {
                if (attribute == null)
                {
                    continue;
                }

                Type type = attribute.InstallerType;
                if (IsValidInstallerType(type, assemblyName) && seen.Add(type))
                {
                    found.Add((attribute.Order, type.FullName, type));
                }
            }

            found.Sort((a, b) =>
            {
                int byOrder = a.Order.CompareTo(b.Order);
                return byOrder != 0 ? byOrder : string.CompareOrdinal(a.Name, b.Name);
            });

            var installers = new List<IServiceInstaller>(found.Count);
            foreach (var (_, _, type) in found)
            {
                try
                {
                    installers.Add((IServiceInstaller)Activator.CreateInstance(type));
                }
                catch (Exception exception)
                {
                    Log.Exception(LogChannels.Services, exception, "Could not create installer " + type.FullName);
                }
            }

            return installers;
        }

        private static bool IsValidInstallerType(Type type, string assemblyName)
        {
            if (type == null)
            {
                Log.Error(LogChannels.Services, "ServiceInstaller attribute with null type in " + assemblyName);
                return false;
            }

            if (!typeof(IServiceInstaller).IsAssignableFrom(type) || type.IsAbstract || type.IsInterface)
            {
                Log.Error(LogChannels.Services, type.FullName + " is not a concrete IServiceInstaller (" + assemblyName + ").");
                return false;
            }

            if (type.GetConstructor(Type.EmptyTypes) == null)
            {
                Log.Error(LogChannels.Services, type.FullName + " needs a public parameterless constructor.");
                return false;
            }

            return true;
        }
    }
}
