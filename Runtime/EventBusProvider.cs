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
    }
}
