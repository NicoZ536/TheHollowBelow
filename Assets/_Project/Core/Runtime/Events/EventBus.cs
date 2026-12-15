using System;
using System.Collections.Generic;
using HollowBelow.Core.Logging;

namespace HollowBelow.Core.Events
{
    /// <summary>
    /// Typed publish/subscribe channel for decoupled, cross-system notifications.
    /// Events are value types (structs) so publishing does not allocate.
    /// Rules (see ARCHITECTURE.md §5):
    /// - Events describe facts that already happened ("DoorOpened"), commands go through service interfaces.
    /// - Main thread only.
    /// - Handlers must not throw; exceptions are caught, logged and do not stop other handlers.
    /// </summary>
    public interface IEventBus
    {
        /// <summary>Subscribes a handler. Dispose the returned token to unsubscribe (idempotent).</summary>
        IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : struct;

        /// <summary>Delivers the event synchronously to all handlers subscribed at the time of the call.</summary>
        void Publish<TEvent>(in TEvent evt) where TEvent : struct;

        int GetSubscriberCount<TEvent>() where TEvent : struct;
    }

    /// <summary>Default <see cref="IEventBus"/> implementation (copy-on-write handler arrays, allocation-free publish).</summary>
    public sealed class EventBus : IEventBus
    {
        private readonly Dictionary<Type, object> _handlerLists = new Dictionary<Type, object>();
        private readonly int _ownerThreadId;

        public EventBus()
        {
            _ownerThreadId = Environment.CurrentManagedThreadId;
        }

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : struct
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            AssertOwnerThread();
            HandlerList<TEvent> list = GetOrCreateList<TEvent>();
            list.Add(handler);
            return new Subscription<TEvent>(list, handler);
        }

        public void Publish<TEvent>(in TEvent evt) where TEvent : struct
        {
            AssertOwnerThread();
            if (!_handlerLists.TryGetValue(typeof(TEvent), out object raw))
            {
                return;
            }

            // Snapshot: handlers added/removed during dispatch take effect on the next publish.
            Action<TEvent>[] handlers = ((HandlerList<TEvent>)raw).Handlers;
            for (int i = 0; i < handlers.Length; i++)
            {
                try
                {
                    handlers[i](evt);
                }
                catch (Exception exception)
                {
                    Log.Exception(LogChannels.Events, exception, "Event handler for " + typeof(TEvent).Name + " threw.");
                }
            }
        }

        public int GetSubscriberCount<TEvent>() where TEvent : struct
        {
            return _handlerLists.TryGetValue(typeof(TEvent), out object raw)
                ? ((HandlerList<TEvent>)raw).Handlers.Length
                : 0;
        }

        private HandlerList<TEvent> GetOrCreateList<TEvent>() where TEvent : struct
        {
            if (_handlerLists.TryGetValue(typeof(TEvent), out object raw))
            {
                return (HandlerList<TEvent>)raw;
            }

            var list = new HandlerList<TEvent>();
            _handlerLists.Add(typeof(TEvent), list);
            return list;
        }

        private void AssertOwnerThread()
        {
            if (Environment.CurrentManagedThreadId != _ownerThreadId)
            {
                throw new InvalidOperationException("EventBus must only be used from the thread that created it (main thread).");
            }
        }

        private sealed class HandlerList<TEvent> where TEvent : struct
        {
            public Action<TEvent>[] Handlers = Array.Empty<Action<TEvent>>();

            public void Add(Action<TEvent> handler)
            {
                var next = new Action<TEvent>[Handlers.Length + 1];
                Array.Copy(Handlers, next, Handlers.Length);
                next[Handlers.Length] = handler;
                Handlers = next;
            }

            public void Remove(Action<TEvent> handler)
            {
                int index = Array.IndexOf(Handlers, handler);
                if (index < 0)
                {
                    return;
                }

                var next = new Action<TEvent>[Handlers.Length - 1];
                if (index > 0)
                {
                    Array.Copy(Handlers, 0, next, 0, index);
                }

                if (index < Handlers.Length - 1)
                {
                    Array.Copy(Handlers, index + 1, next, index, Handlers.Length - index - 1);
                }

                Handlers = next;
            }
        }

        private sealed class Subscription<TEvent> : IDisposable where TEvent : struct
        {
            private HandlerList<TEvent> _list;
            private Action<TEvent> _handler;

            public Subscription(HandlerList<TEvent> list, Action<TEvent> handler)
            {
                _list = list;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_list == null)
                {
                    return;
                }

                _list.Remove(_handler);
                _list = null;
                _handler = null;
            }
        }
    }
}
