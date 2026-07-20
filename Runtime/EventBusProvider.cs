using UnityEngine;

namespace TechCosmos.EventBus.Runtime
{
    /// <summary>
    /// 全局默认 Bus 访问点。项目可在启动时替换 Instance 实现（如带日志、网络的 Bus）。
    /// </summary>
    public static class EventBusProvider
    {
        private static IEventBus _instance = new EventBus();

        public static IEventBus Instance
        {
            get => _instance;
            set => _instance = value ?? new EventBus();
        }

        public static void Reset() => _instance = new EventBus();

        /// <summary>
        /// Disable Domain Reload 时静态 Bus 不会随进 Play 清空；
        /// SubsystemRegistration 仍会执行，在此重置避免订阅指向已销毁对象。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlayModeEnter() => Reset();
    }
}
