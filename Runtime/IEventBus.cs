using System;
using System.Collections.Generic;

namespace TechCosmos.EventBus.Runtime
{
    /// <summary>
    /// 事件总线契约。框架之间不互相引用时，可由项目定义 struct 事件并通过 Bus 传递。
    /// </summary>
    public interface IEventBus
    {
        IDisposable Subscribe<TEvent>(Action<TEvent> handler);

        IDisposable Subscribe<TEvent>(Action<TEvent> handler, int priority);

        IDisposable SubscribeOnce<TEvent>(Action<TEvent> handler);

        void Unsubscribe<TEvent>(Action<TEvent> handler);

        void Publish<TEvent>(TEvent evt);

        void PublishSafe<TEvent>(TEvent evt);

        bool HasSubscribers<TEvent>();

        void Clear();
    }

    /// <summary>可释放的订阅句柄。</summary>
    public interface IEventSubscription : IDisposable
    {
        bool IsActive { get; }
    }
}
