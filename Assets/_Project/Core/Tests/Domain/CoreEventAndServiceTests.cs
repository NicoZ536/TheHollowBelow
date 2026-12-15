using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using NUnit.Framework;

namespace HollowBelow.Core.Tests
{
    /// <summary>Captures log output; installed per test so failures inside handlers are observable.</summary>
    internal sealed class CapturingLogSink : ILogSink
    {
        public readonly List<string> Messages = new List<string>();
        public readonly List<Exception> Exceptions = new List<Exception>();

        public void Write(LogLevel level, string channel, string message, Exception exception)
        {
            Messages.Add(level + ":" + channel + ":" + message);
            if (exception != null)
            {
                Exceptions.Add(exception);
            }
        }
    }

    public abstract class LoggingTestBase
    {
        internal CapturingLogSink Sink;
        private ILogSink _previousSink;
        private LogLevel _previousLevel;

        [SetUp]
        public void InstallSink()
        {
            _previousSink = Log.Sink;
            _previousLevel = Log.MinimumLevel;
            Sink = new CapturingLogSink();
            Log.SetSink(Sink);
            Log.MinimumLevel = LogLevel.Trace;
        }

        [TearDown]
        public void RestoreSink()
        {
            Log.SetSink(_previousSink);
            Log.MinimumLevel = _previousLevel;
        }
    }

    public readonly struct TestEvent
    {
        public TestEvent(int value)
        {
            Value = value;
        }

        public int Value { get; }
    }

    public readonly struct OtherEvent
    {
    }

    public class EventBusTests : LoggingTestBase
    {
        [Test]
        public void Publish_DeliversToAllSubscribersInOrder()
        {
            var bus = new EventBus();
            var received = new List<string>();
            bus.Subscribe<TestEvent>(e => received.Add("a" + e.Value));
            bus.Subscribe<TestEvent>(e => received.Add("b" + e.Value));

            bus.Publish(new TestEvent(7));

            Assert.That(received, Is.EqualTo(new[] { "a7", "b7" }));
        }

        [Test]
        public void Publish_OnlyMatchingEventType()
        {
            var bus = new EventBus();
            int count = 0;
            bus.Subscribe<TestEvent>(_ => count++);

            bus.Publish(new OtherEvent());

            Assert.That(count, Is.EqualTo(0));
        }

        [Test]
        public void Dispose_Unsubscribes_AndIsIdempotent()
        {
            var bus = new EventBus();
            int count = 0;
            IDisposable token = bus.Subscribe<TestEvent>(_ => count++);

            token.Dispose();
            token.Dispose();
            bus.Publish(new TestEvent(1));

            Assert.That(count, Is.EqualTo(0));
            Assert.That(bus.GetSubscriberCount<TestEvent>(), Is.EqualTo(0));
        }

        [Test]
        public void ThrowingHandler_IsLogged_AndOthersStillRun()
        {
            var bus = new EventBus();
            int count = 0;
            bus.Subscribe<TestEvent>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<TestEvent>(_ => count++);

            bus.Publish(new TestEvent(1));

            Assert.That(count, Is.EqualTo(1));
            Assert.That(Sink.Exceptions.Count, Is.EqualTo(1));
        }

        [Test]
        public void SubscribeDuringPublish_TakesEffectNextPublish()
        {
            var bus = new EventBus();
            int late = 0;
            bus.Subscribe<TestEvent>(_ => bus.Subscribe<TestEvent>(__ => late++));

            bus.Publish(new TestEvent(1));
            Assert.That(late, Is.EqualTo(0));

            bus.Publish(new TestEvent(2));
            Assert.That(late, Is.EqualTo(1));
        }

        [Test]
        public void UnsubscribeDuringPublish_DoesNotSkipOtherHandlers()
        {
            var bus = new EventBus();
            var calls = new List<int>();
            IDisposable second = null;
            bus.Subscribe<TestEvent>(_ =>
            {
                calls.Add(1);
                second.Dispose();
            });
            second = bus.Subscribe<TestEvent>(_ => calls.Add(2));
            bus.Subscribe<TestEvent>(_ => calls.Add(3));

            bus.Publish(new TestEvent(0));
            bus.Publish(new TestEvent(0));

            Assert.That(calls, Is.EqualTo(new[] { 1, 2, 3, 1, 3 }));
        }

        [Test]
        public void Subscribe_NullHandler_Throws()
        {
            var bus = new EventBus();
            Assert.Throws<ArgumentNullException>(() => bus.Subscribe<TestEvent>(null));
        }
    }

    public interface IFoo
    {
    }

    public interface IBar
    {
    }

    public class ServiceRegistryTests : LoggingTestBase
    {
        private sealed class Service : IFoo, IBar, IInitializable, IDisposable
        {
            private readonly List<string> _journal;
            private readonly string _name;

            public Service(List<string> journal, string name)
            {
                _journal = journal;
                _name = name;
            }

            public void Initialize() => _journal.Add("init:" + _name);

            public void Dispose() => _journal.Add("dispose:" + _name);
        }

        [Test]
        public void RegisterAndResolve()
        {
            var registry = new ServiceRegistry();
            var service = new Service(new List<string>(), "a");
            registry.Register<IFoo>(service);

            Assert.That(registry.Resolve<IFoo>(), Is.SameAs(service));
            Assert.That(registry.TryResolve(out IBar _), Is.False);
            Assert.Throws<ServiceNotFoundException>(() => registry.Resolve<IBar>());
        }

        [Test]
        public void DuplicateContract_Throws()
        {
            var registry = new ServiceRegistry();
            registry.Register<IFoo>(new Service(new List<string>(), "a"));
            Assert.Throws<InvalidOperationException>(() => registry.Register<IFoo>(new Service(new List<string>(), "b")));
        }

        [Test]
        public void Lifecycle_InitOncePerInstance_DisposeReverse()
        {
            var journal = new List<string>();
            var registry = new ServiceRegistry();
            var a = new Service(journal, "a");
            var b = new Service(journal, "b");
            registry.Register<IFoo>(a);
            registry.Register<IBar>(a); // same instance, two contracts
            registry.Register<IDisposable>(b);

            registry.InitializeAll();
            registry.InitializeAll(); // second call must not re-initialize
            registry.DisposeAll();

            Assert.That(journal, Is.EqualTo(new[] { "init:a", "init:b", "dispose:b", "dispose:a" }));
        }

        [Test]
        public void Unregister_OnlyMatchingInstance()
        {
            var registry = new ServiceRegistry();
            var a = new Service(new List<string>(), "a");
            var b = new Service(new List<string>(), "b");
            registry.Register<IFoo>(a);

            Assert.That(registry.Unregister<IFoo>(b), Is.False);
            Assert.That(registry.Unregister<IFoo>(a), Is.True);
            Assert.That(registry.IsRegistered<IFoo>(), Is.False);
        }

        [Test]
        public void FailingInitialize_IsCountedAndLogged()
        {
            var registry = new ServiceRegistry();
            registry.Register<IInitializable>(new ThrowingInit());

            int failures = registry.InitializeAll();

            Assert.That(failures, Is.EqualTo(1));
            Assert.That(Sink.Exceptions.Count, Is.EqualTo(1));
        }

        private sealed class ThrowingInit : IInitializable
        {
            public void Initialize() => throw new InvalidOperationException("nope");
        }
    }

    public sealed class FirstInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context) => registry.Register<IFoo>(new FooImpl());

        private sealed class FooImpl : IFoo
        {
        }
    }

    public sealed class SecondInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            // Depends on nothing at install time; wiring happens in Initialize.
        }
    }

    public sealed class NotAnInstaller
    {
    }

    public class InstallerDiscoveryTests : LoggingTestBase
    {
        [Test]
        public void CreateInstallers_SortsByOrderThenName_AndSkipsInvalid()
        {
            var declarations = new List<(string, ServiceInstallerAttribute)>
            {
                ("HollowBelow.B", new ServiceInstallerAttribute(typeof(SecondInstaller), ServiceInstallOrder.Gameplay)),
                ("HollowBelow.A", new ServiceInstallerAttribute(typeof(FirstInstaller), ServiceInstallOrder.Core)),
                ("HollowBelow.A", new ServiceInstallerAttribute(typeof(FirstInstaller), ServiceInstallOrder.Core)), // duplicate
                ("HollowBelow.C", new ServiceInstallerAttribute(typeof(NotAnInstaller), 0)),
                ("HollowBelow.D", new ServiceInstallerAttribute(null, 0))
            };

            IReadOnlyList<IServiceInstaller> installers = InstallerDiscovery.CreateInstallers(declarations);

            Assert.That(installers.Count, Is.EqualTo(2));
            Assert.That(installers[0], Is.InstanceOf<FirstInstaller>());
            Assert.That(installers[1], Is.InstanceOf<SecondInstaller>());
            Assert.That(Sink.Messages.Count, Is.EqualTo(2)); // two invalid declarations logged
        }

        [Test]
        public void Discover_IgnoresAssembliesWithoutPrefix()
        {
            IReadOnlyList<IServiceInstaller> installers = InstallerDiscovery.Discover(new[] { typeof(object).Assembly });
            Assert.That(installers, Is.Empty);
        }
    }

    public class StableIdTests
    {
        [TestCase("item.keycard_medical", true)]
        [TestCase("zone.z2_medical", true)]
        [TestCase("a", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("Item.Upper", false)]
        [TestCase(".leading", false)]
        [TestCase("trailing.", false)]
        [TestCase("double..dot", false)]
        [TestCase("space here", false)]
        [TestCase("../escape", false)]
        [TestCase("dash-not-allowed", false)]
        public void IsValid(string id, bool expected)
        {
            Assert.That(StableIds.IsValid(id), Is.EqualTo(expected));
        }

        [Test]
        public void MaxLength_IsEnforced()
        {
            Assert.That(StableIds.IsValid(new string('a', StableIds.MaxLength)), Is.True);
            Assert.That(StableIds.IsValid(new string('a', StableIds.MaxLength + 1)), Is.False);
        }

        [Test]
        public void GetCategory()
        {
            Assert.That(StableIds.GetCategory("item.keycard"), Is.EqualTo("item"));
            Assert.That(StableIds.GetCategory("plain"), Is.EqualTo("plain"));
        }
    }

    public class GameStateMachineTests : LoggingTestBase
    {
        [Test]
        public void AllowedTransition_PublishesEvent()
        {
            var bus = new EventBus();
            var machine = new GameStateMachine(bus);
            GameStateChanged? received = null;
            bus.Subscribe<GameStateChanged>(e => received = e);

            Assert.That(machine.TryTransition(GameState.MainMenu), Is.True);
            Assert.That(machine.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(received.HasValue, Is.True);
            Assert.That(received.Value.Previous, Is.EqualTo(GameState.Boot));
            Assert.That(received.Value.Current, Is.EqualTo(GameState.MainMenu));
        }

        [Test]
        public void ForbiddenTransition_IsRejected()
        {
            var machine = new GameStateMachine(new EventBus());
            Assert.That(machine.TryTransition(GameState.Paused), Is.False);
            Assert.That(machine.Current, Is.EqualTo(GameState.Boot));
        }

        [Test]
        public void PauseRemembersPrevious()
        {
            var machine = new GameStateMachine(new EventBus(), GameState.Playing);
            machine.TryTransition(GameState.Paused);
            Assert.That(machine.Previous, Is.EqualTo(GameState.Playing));
            Assert.That(machine.TryTransition(machine.Previous), Is.True);
        }

        [Test]
        public void EveryStateHasAnExit()
        {
            foreach (GameState state in Enum.GetValues(typeof(GameState)))
            {
                var machine = new GameStateMachine(null, state);
                bool anyExit = false;
                foreach (GameState target in Enum.GetValues(typeof(GameState)))
                {
                    anyExit |= machine.CanTransition(target);
                }

                Assert.That(anyExit, Is.True, state + " is a dead end.");
            }
        }
    }

    public class TickSchedulerTests : LoggingTestBase
    {
        private sealed class Recorder : ITickable
        {
            private readonly List<string> _journal;
            private readonly string _name;

            public Recorder(List<string> journal, string name)
            {
                _journal = journal;
                _name = name;
            }

            public float LastDelta { get; private set; }

            public int Count { get; private set; }

            public void Tick(float deltaTime)
            {
                LastDelta = deltaTime;
                Count++;
                _journal.Add(_name);
            }
        }

        [Test]
        public void RunsInOrderThenRegistration()
        {
            var journal = new List<string>();
            var scheduler = new TickScheduler();
            scheduler.Register(new Recorder(journal, "late"), TickPhase.Update, 10);
            scheduler.Register(new Recorder(journal, "early1"), TickPhase.Update, -5);
            scheduler.Register(new Recorder(journal, "early2"), TickPhase.Update, -5);
            scheduler.Register(new Recorder(journal, "other_phase"), TickPhase.LateUpdate);

            scheduler.Run(TickPhase.Update, 0.016f);

            Assert.That(journal, Is.EqualTo(new[] { "early1", "early2", "late" }));
        }

        [Test]
        public void IntervalTick_AccumulatesDelta()
        {
            var journal = new List<string>();
            var scheduler = new TickScheduler();
            var sliced = new Recorder(journal, "ai");
            scheduler.Register(sliced, TickPhase.Update, 0, 0.1f);

            for (int i = 0; i < 5; i++)
            {
                scheduler.Run(TickPhase.Update, 0.03f);
            }

            // 0.03 * 4 = 0.12 >= 0.1 -> one tick after the 4th frame with the accumulated delta; 5th frame accumulates again.
            Assert.That(sliced.Count, Is.EqualTo(1));
            Assert.That(sliced.LastDelta, Is.EqualTo(0.12f).Within(1e-5f));
        }

        [Test]
        public void DisposeToken_StopsTicking_ExceptionsAreIsolated()
        {
            var journal = new List<string>();
            var scheduler = new TickScheduler();
            var a = new Recorder(journal, "a");
            IDisposable token = scheduler.Register(a, TickPhase.Update);
            scheduler.Register(new Thrower(), TickPhase.Update);

            scheduler.Run(TickPhase.Update, 0.01f);
            token.Dispose();
            scheduler.Run(TickPhase.Update, 0.01f);

            Assert.That(a.Count, Is.EqualTo(1));
            Assert.That(Sink.Exceptions.Count, Is.EqualTo(2));
            Assert.That(scheduler.GetCount(TickPhase.Update), Is.EqualTo(1));
        }

        [Test]
        public void InvalidInterval_Throws()
        {
            var scheduler = new TickScheduler();
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Register(new Thrower(), TickPhase.Update, 0, -1f));
        }

        private sealed class Thrower : ITickable
        {
            public void Tick(float deltaTime) => throw new InvalidOperationException("tick");
        }
    }

    public class TimeScalePolicyTests
    {
        [Test]
        public void OnlyPausedFreezesTime()
        {
            foreach (GameState state in Enum.GetValues(typeof(GameState)))
            {
                Assert.That(TimeScalePolicy.For(state), Is.EqualTo(state == GameState.Paused ? 0f : 1f), state.ToString());
            }
        }
    }
}
