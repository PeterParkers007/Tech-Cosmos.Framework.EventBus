using System;
using System.Collections.Generic;

namespace TechCosmos.EventBus.Runtime
{
    /// <summary>
    /// 内存事件总线：按事件类型分发，支持优先级、一次性订阅与安全发布。
    /// <para>
    /// 发布路径不分配：每个事件的处理器快照在订阅/退订时重建一次，
    /// Publish 只读取缓存的数组引用。一次性订阅的移除列表按需创建。
    /// </para>
    /// </summary>
    public sealed class EventBus : IEventBus
    {
        private sealed class HandlerEntry
        {
            public Delegate Handler;
            public int Priority;
            public bool Once;
        }

        private sealed class Channel
        {
            /// <summary>按优先级降序、同优先级按注册顺序（稳定）。</summary>
            public readonly List<HandlerEntry> Entries = new List<HandlerEntry>();

            /// <summary>发布时读取的快照；订阅/退订时整体替换。</summary>
            public HandlerEntry[] Snapshot = Array.Empty<HandlerEntry>();
        }

        private readonly Dictionary<Type, Channel> _handlers = new Dictionary<Type, Channel>();
        private readonly object _lock = new object();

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
                return _handlers.TryGetValue(typeof(TEvent), out var channel) && channel.Entries.Count > 0;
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
                if (!_handlers.TryGetValue(eventType, out var channel))
                {
                    channel = new Channel();
                    _handlers[eventType] = channel;
                }

                // 稳定插入：优先级高的在前；同优先级追加到已有同优先级之后
                var entries = channel.Entries;
                var index = entries.Count;
                while (index > 0 && entries[index - 1].Priority < priority)
                    index--;

                entries.Insert(index, new HandlerEntry { Handler = handler, Priority = priority, Once = once });
                RebuildSnapshot(channel);
            }

            return new Subscription(this, eventType, handler);
        }

        private void InvokeHandlers<TEvent>(TEvent evt, bool swallowExceptions)
        {
            HandlerEntry[] snapshot;
            lock (_lock)
            {
                if (!_handlers.TryGetValue(typeof(TEvent), out var channel) || channel.Entries.Count == 0)
                    return;

                snapshot = channel.Snapshot;
            }

            // 只有真的遇到一次性订阅才分配
            List<Delegate> toRemove = null;

            for (int i = 0; i < snapshot.Length; i++)
            {
                var entry = snapshot[i];
                if (entry.Handler is not Action<TEvent> handler) continue;

                try
                {
                    handler.Invoke(evt);
                }
                catch (Exception)
                {
                    if (!swallowExceptions) throw;
                }

                if (entry.Once)
                    (toRemove ??= new List<Delegate>()).Add(entry.Handler);
            }

            if (toRemove == null) return;

            lock (_lock)
            {
                if (!_handlers.TryGetValue(typeof(TEvent), out var channel)) return;

                // 与旧实现一致：同一处理器的所有登记都会被移除
                for (int r = 0; r < toRemove.Count; r++)
                {
                    var handler = toRemove[r];
                    for (int i = channel.Entries.Count - 1; i >= 0; i--)
                    {
                        if (channel.Entries[i].Handler == handler)
                            channel.Entries.RemoveAt(i);
                    }
                }

                if (channel.Entries.Count == 0)
                    _handlers.Remove(typeof(TEvent));
                else
                    RebuildSnapshot(channel);
            }
        }

        private static void RebuildSnapshot(Channel channel)
        {
            var entries = channel.Entries;
            var snapshot = new HandlerEntry[entries.Count];
            entries.CopyTo(snapshot, 0);
            channel.Snapshot = snapshot;
        }

        private void RemoveHandler(Type eventType, Delegate handler)
        {
            lock (_lock)
            {
                if (!_handlers.TryGetValue(eventType, out var channel)) return;

                var entries = channel.Entries;
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    if (entries[i].Handler == handler)
                        entries.RemoveAt(i);
                }

                if (entries.Count == 0)
                    _handlers.Remove(eventType);
                else
                    RebuildSnapshot(channel);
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
