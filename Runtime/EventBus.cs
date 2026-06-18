using System;
using System.Collections.Generic;

namespace TechCosmos.EventBus.Runtime
{
    /// <summary>
    /// 内存事件总线：按事件类型分发，支持优先级、一次性订阅与安全发布。
    /// </summary>
    public sealed class EventBus : IEventBus
    {
        private sealed class HandlerEntry
        {
            public Delegate Handler;
            public int Priority;
            public bool Once;
        }

        private readonly Dictionary<Type, List<HandlerEntry>> _handlers = new();
        private readonly object _lock = new();

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
            => Subscribe(handler, priority: 0);

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler, int priority)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            return AddHandler(typeof(TEvent), handler, priority, once: false);
        }

        public IDisposable SubscribeOnce<TEvent>(Action<TEvent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            return AddHandler(typeof(TEvent), handler, priority: 0, once: true);
        }

        public void Unsubscribe<TEvent>(Action<TEvent> handler)
        {
            if (handler == null) return;
            RemoveHandler(typeof(TEvent), handler);
        }

        public void Publish<TEvent>(TEvent evt) => InvokeHandlers<TEvent>(evt, swallowExceptions: false);

        public void PublishSafe<TEvent>(TEvent evt) => InvokeHandlers<TEvent>(evt, swallowExceptions: true);

        public bool HasSubscribers<TEvent>()
        {
            lock (_lock)
                return _handlers.TryGetValue(typeof(TEvent), out var list) && list.Count > 0;
        }

        public void Clear()
        {
            lock (_lock)
                _handlers.Clear();
        }

        private IDisposable AddHandler(Type eventType, Delegate handler, int priority, bool once)
        {
            lock (_lock)
            {
                if (!_handlers.TryGetValue(eventType, out var list))
                {
                    list = new List<HandlerEntry>();
                    _handlers[eventType] = list;
                }

                list.Add(new HandlerEntry { Handler = handler, Priority = priority, Once = once });
                list.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            }

            return new Subscription(this, eventType, handler);
        }

        private void InvokeHandlers<TEvent>(TEvent evt, bool swallowExceptions)
        {
            HandlerEntry[] snapshot;
            lock (_lock)
            {
                if (!_handlers.TryGetValue(typeof(TEvent), out var list) || list.Count == 0)
                    return;

                snapshot = list.ToArray();
            }

            var toRemove = new List<Delegate>();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (snapshot[i].Handler is not Action<TEvent> handler) continue;

                try
                {
                    handler.Invoke(evt);
                }
                catch (Exception)
                {
                    if (!swallowExceptions) throw;
                }

                if (snapshot[i].Once)
                    toRemove.Add(snapshot[i].Handler);
            }

            if (toRemove.Count == 0) return;

            lock (_lock)
            {
                if (!_handlers.TryGetValue(typeof(TEvent), out var list)) return;
                for (int i = 0; i < toRemove.Count; i++)
                    list.RemoveAll(e => e.Handler == toRemove[i]);
                if (list.Count == 0)
                    _handlers.Remove(typeof(TEvent));
            }
        }

        private void RemoveHandler(Type eventType, Delegate handler)
        {
            lock (_lock)
            {
                if (!_handlers.TryGetValue(eventType, out var list)) return;
                list.RemoveAll(e => e.Handler == handler);
                if (list.Count == 0)
                    _handlers.Remove(eventType);
            }
        }

        private sealed class Subscription : IEventSubscription
        {
            private EventBus _bus;
            private readonly Type _eventType;
            private readonly Delegate _handler;

            public bool IsActive => _bus != null;

            public Subscription(EventBus bus, Type eventType, Delegate handler)
            {
                _bus = bus;
                _eventType = eventType;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_bus == null) return;
                _bus.RemoveHandler(_eventType, _handler);
                _bus = null;
            }
        }
    }
}
