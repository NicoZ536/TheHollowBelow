using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HollowBelow.Core.Logging;

namespace HollowBelow.Core.Services
{
    /// <summary>
    /// Explicit service registry (composition root pattern). No reflection, no auto-wiring.
    /// Services are registered by their contract interface and resolved once (Awake/Initialize), then cached.
    /// Never resolve inside per-frame code.
    /// </summary>
    public interface IServiceRegistry
    {
        /// <summary>Registers <paramref name="implementation"/> as <typeparamref name="TService"/>. Throws if the contract is already registered.</summary>
        void Register<TService>(TService implementation) where TService : class;

        /// <summary>Removes the registration if it currently points to <paramref name="implementation"/>.</summary>
        bool Unregister<TService>(TService implementation) where TService : class;

        bool TryResolve<TService>(out TService service) where TService : class;

        /// <summary>Resolves a mandatory dependency. Throws <see cref="ServiceNotFoundException"/> when missing.</summary>
        TService Resolve<TService>() where TService : class;

        bool IsRegistered<TService>() where TService : class;
    }

    /// <summary>Implemented by services that need all other services registered before they can wire up.</summary>
    public interface IInitializable
    {
        void Initialize();
    }

    public sealed class ServiceNotFoundException : Exception
    {
        public ServiceNotFoundException(Type serviceType)
            : base("Service not registered: " + serviceType.FullName + ". Check the owning session's installer and ARCHITECTURE.md §4.")
        {
            ServiceType = serviceType;
        }

        public Type ServiceType { get; }
    }

    /// <summary>
    /// Default registry with deterministic lifecycle:
    /// <see cref="InitializeAll"/> calls <see cref="IInitializable.Initialize"/> once per distinct instance in registration order,
    /// <see cref="DisposeAll"/> disposes distinct <see cref="IDisposable"/> instances in reverse order.
    /// </summary>
    public sealed class ServiceRegistry : IServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();
        private readonly List<object> _instancesInOrder = new List<object>();
        private readonly HashSet<object> _knownInstances = new HashSet<object>(ReferenceComparer.Instance);
        private readonly HashSet<object> _initialized = new HashSet<object>(ReferenceComparer.Instance);
        private bool _isDisposed;

        public void Register<TService>(TService implementation) where TService : class
        {
            ThrowIfDisposed();
            if (implementation == null)
            {
                throw new ArgumentNullException(nameof(implementation));
            }

            Type contract = typeof(TService);
            if (_services.TryGetValue(contract, out object existing))
            {
                throw new InvalidOperationException(
                    "Service contract " + contract.FullName + " is already registered by " + existing.GetType().FullName +
                    ". Each contract has exactly one owner (AGENT_PROTOCOL.md §4).");
            }

            _services.Add(contract, implementation);
            if (_knownInstances.Add(implementation))
            {
                _instancesInOrder.Add(implementation);
            }
        }

        public bool Unregister<TService>(TService implementation) where TService : class
        {
            Type contract = typeof(TService);
            if (implementation == null || !_services.TryGetValue(contract, out object existing) || !ReferenceEquals(existing, implementation))
            {
                return false;
            }

            _services.Remove(contract);
            if (!_services.ContainsValueByReference(implementation))
            {
                _knownInstances.Remove(implementation);
                _instancesInOrder.Remove(implementation);
                _initialized.Remove(implementation);
            }

            return true;
        }

        public bool TryResolve<TService>(out TService service) where TService : class
        {
            if (_services.TryGetValue(typeof(TService), out object raw))
            {
                service = (TService)raw;
                return true;
            }

            service = null;
            return false;
        }

        public TService Resolve<TService>() where TService : class
        {
            if (TryResolve(out TService service))
            {
                return service;
            }

            throw new ServiceNotFoundException(typeof(TService));
        }

        public bool IsRegistered<TService>() where TService : class
        {
            return _services.ContainsKey(typeof(TService));
        }

        /// <summary>Initializes every not-yet-initialized instance. Safe to call again after late registrations.</summary>
        /// <returns>Number of instances whose initialization threw (logged).</returns>
        public int InitializeAll()
        {
            ThrowIfDisposed();
            int failures = 0;

            // Copy: Initialize() may register further services.
            object[] snapshot = _instancesInOrder.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                object instance = snapshot[i];
                if (!(instance is IInitializable initializable) || !_initialized.Add(instance))
                {
                    continue;
                }

                try
                {
                    initializable.Initialize();
                }
                catch (Exception exception)
                {
                    failures++;
                    Log.Exception(LogChannels.Services, exception, "Initialize failed for " + instance.GetType().FullName);
                }
            }

            return failures;
        }

        /// <summary>Disposes all distinct instances in reverse registration order and clears the registry.</summary>
        public void DisposeAll()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            for (int i = _instancesInOrder.Count - 1; i >= 0; i--)
            {
                if (_instancesInOrder[i] is IDisposable disposable)
                {
                    try
                    {
                        disposable.Dispose();
                    }
                    catch (Exception exception)
                    {
                        Log.Exception(LogChannels.Services, exception, "Dispose failed for " + _instancesInOrder[i].GetType().FullName);
                    }
                }
            }

            _services.Clear();
            _instancesInOrder.Clear();
            _knownInstances.Clear();
            _initialized.Clear();
        }

        private void ThrowIfDisposed()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(ServiceRegistry));
            }
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();

            public new bool Equals(object x, object y) => ReferenceEquals(x, y);

            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }

    internal static class ServiceDictionaryExtensions
    {
        public static bool ContainsValueByReference(this Dictionary<Type, object> dictionary, object instance)
        {
            foreach (KeyValuePair<Type, object> pair in dictionary)
            {
                if (ReferenceEquals(pair.Value, instance))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
