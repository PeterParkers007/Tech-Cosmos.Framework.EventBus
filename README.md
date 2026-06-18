# Tech-Cosmos Event Bus

> **版本**: 1.0.0 | **命名空间**: `TechCosmos.EventBus.Runtime` | **Unity**: 2022.3+

---

## 1. 概述

类型安全的 **进程内事件总线**，用于框架之间 **零引用** 的松散集成。

EventBus **不认识** Input、Skill、Target、Combat。  
只按 **CLR 类型** 分发 **项目定义的 struct 事件**。

---

## 2. 何时使用

| 场景 | 建议 |
|------|------|
| Adapter 内直接调用 Hub | 不必用 Bus |
| 多个系统监听同一业务事件 | 用 Bus |
| 模块懒加载、不想硬依赖 | 用 Bus |

Bus 是 **可选胶水**，不是必选中间件。

---

## 3. 设计原则

```
Publisher ──Publish(MyEvent)──► EventBus ──► Subscriber A
                                      └──► Subscriber B

Publisher 与 Subscriber 互不引用，只共享 MyEvent 类型定义（通常在项目层）
```

---

## 4. 快速开始

### 4.1 在项目层定义事件

```csharp
// YourGame.Events/CastConfirmedEvent.cs — 不在任何 Framework 包内
public struct CastConfirmedEvent
{
    public EntityHandle Caster;
    public EntityHandle Target;
    public Float3 Point;
    public string ActionId;
}
```

### 4.2 订阅与发布

```csharp
using TechCosmos.EventBus.Runtime;

var bus = EventBusProvider.Instance;

using (bus.Subscribe<CastConfirmedEvent>(OnCastConfirmed))
{
    bus.Publish(new CastConfirmedEvent { ... });
}

void OnCastConfirmed(CastConfirmedEvent e)
{
    // Skill Adapter 在此 TriggerEvent
}
```

---

## 5. API 参考

| 类型 | 职责 |
|------|------|
| `IEventBus` | Subscribe / Publish / Clear |
| `EventBus` | 默认内存实现 |
| `EventBusProvider` | 全局 Instance，可替换 |

---

## 6. 与直接 Adapter 对比

**直接 Adapter（推荐默认）**

```
InputHub → CastFlowAdapter → TargetingHub → CastFlowAdapter → Skill.TriggerEvent
```

**EventBus 模式**

```
InputHub → Adapter → Publish(InputPerformedEvent)
TargetingBackend → Publish(TargetSelectedEvent)
SkillAdapter 订阅 TargetSelectedEvent → TriggerEvent
```

两种可混用。Bus 适合事件源很多的项目。

---

## 7. 线程安全

`EventBus` 在 Subscribe/Unsubscribe 时使用锁；Publish 快照 handler 数组后调用。  
Unity 主线程使用足够。

---

## 8. 禁止事项

- ❌ 在 EventBus 包内定义业务事件（应放项目层）
- ❌ 在 EventBus 包内引用其它 Tech-Cosmos 框架
- ❌ 用 Bus 替代 SkillContext 传递完整战斗上下文（应显式映射）

---

## 9. 程序集

`TechCosmos.EventBus.Runtime` — 无 Unity 引用，依赖 Core。

---

**Tech-Cosmos Event Bus** — 互不认识，也能协作。
