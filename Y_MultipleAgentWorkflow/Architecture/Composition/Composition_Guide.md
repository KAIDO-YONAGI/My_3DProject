# 组合与空值处理 Guide

文档 ID：`ARCH-COMPOSITION-GUIDE`
状态：`Active`
最后更新：`2026-12-10`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](../../Workflow/Workflow_Guide.md#维护规则)。

## 文档内目录

- [1. 触发线索](#1-触发线索)
- [2. 当前实现](#2-当前实现)
  - [2.1 单例基类与两种访问语义](#21-单例基类与两种访问语义)
  - [2.2 序列化引用校验](#22-序列化引用校验)
  - [2.3 空值分类与判定](#23-空值分类与判定)
  - [2.4 允许暂缺的初始化期与生命周期路径](#24-允许暂缺的初始化期与生命周期路径)
  - [2.5 订阅、退订与就绪标记](#25-订阅退订与就绪标记)
  - [2.6 组件状态与协作对象](#26-组件状态与协作对象)
- [3. 约定与硬边界](#3-约定与硬边界)
  - [3.1 禁止 `Instance?.Method()`](#31-禁止-instancemethod)
  - [3.2 必填引用不在调用点判空](#32-必填引用不在调用点判空)
  - [3.3 断言只在编辑器与开发构建生效](#33-断言只在编辑器与开发构建生效)
  - [3.4 可选引用必须写明留空语义](#34-可选引用必须写明留空语义)
  - [3.5 `RequiredInstance` 的使用边界](#35-requiredinstance-的使用边界)
  - [3.6 集合容器与元素分别判定](#36-集合容器与元素分别判定)
  - [3.7 组件唯一性不在代码里声明](#37-组件唯一性不在代码里声明)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

权威范围：单例访问、序列化引用校验、空值分类与初始化时序约定。具体业务链路归各业务域 Guide，本文件不复制字段配置与场景接线。

## 1. 触发线索

| 线索 | 指向 |
|---|---|
| `单例`、`YSingleton`、`Instance`、`RequiredInstance`、单例为 null | §2.1、§3.5 |
| `序列化引用`、Inspector 拖引用、资产缺失、Awake 校验 | §2.2、§3.2 |
| `Debug.Assert`、断言、数组元素、集合校验 | §2.2、§3.6 |
| `空值`、可选引用、留空、运行时注入 | §2.3、§3.4 |
| `初始化顺序`、`OnSingletonInitialized`、管理器尚未注册 | §2.4 |
| `订阅`、`退订`、就绪标记、重复判空 | §2.5 |
| 组件状态、协作对象、资源生命周期 | §2.6 |
| `DisallowMultipleComponent`、组件唯一性、同物体多份 | §3.7 |
| `?.`、`Instance?.`、防御性兜底 | §3.1、§3.2 |

## 2. 当前实现

### 2.1 单例基类与两种访问语义

`YSingleton<T>` 位于 `Assets/Core/Scripts/Common/YSingleton.cs`。`Awake` 先做重复实例判定，命中时停用组件、`Destroy(this)` 后直接返回；合法实例写入静态字段并调用钩子 `OnSingletonInitialized()`；`OnDestroy` 只在当前实例匹配时复位。`Instance` 只读、无惰性创建。

两种访问语义：

- `Instance`：允许为空。供初始化期、销毁期、未连接、批处理、组件测试隔离等允许暂缺的路径使用，调用点保留判空并写明原因。
- `RequiredInstance`：必需依赖。未注册或已销毁时抛出带类型名的 `InvalidOperationException`，调用点直接使用。

当前单例：`SceneChanger`、`UIManager`、`TimeManager`、`AudioPlayerManager`、`NetworkCharacterManager`、`VoxelPlatformDestruction`、`VoxelPlatformManager`、`InventoryManager`、`StatsManager`。

### 2.2 序列化引用校验

必填的序列化引用（组件、配置资产、事件资产、数组元素）在 `Awake` 或 `OnSingletonInitialized` 中校验一次，形态为：

```csharp
Debug.Assert(loadEventSO != null,
    $"{nameof(loadEventSO)} 未指定：场景切换请求无法广播。", this);
```

消息由字段名与缺失后果组成；数组按下标逐个断言。校验后调用点直接解引用，不在调用点判空。

校验入口按组件类型划分：

- 单例组件在 `OnSingletonInitialized` 中校验序列化引用与跨字段一致性，例如 `UIManager` 的画布事件表、`InventoryManager` 的掉落 Prefab 拾取事件与物品栏事件一致。
- 普通组件在 `Awake` 中校验，例如 `InitialLoad`、`Attack`、`VoxelPlatformRegister`、`CharacterMotionSync`、`AudioTriggerManager`、`ButtonSceneToggler`。
- 角色视觉在装配期由 `CharacterVisual.TryValidate` 校验并返回缺失原因。

### 2.3 空值分类与判定

四类空值，处理方式不同：

| 类别 | 判定 | 处理 | 示例 |
|---|---|---|---|
| 必填配置缺失 | 自有场景或 Prefab 应配置，缺失会让对应功能静默失效 | `Awake`/`OnSingletonInitialized` 断言，调用点直接使用 | `InitialLoad.persistentScenes`、`VoxelPlatformRegister.registerEvent`、`UIManager.toggleCanvasEvents` |
| 可留空配置 | `Tooltip` 或注释写明留空语义 | 不做断言，保留判空 | `VoxelPlatformDestructionTrigger.gameStartEventSO`、`UIManager.inputBindings`、`SceneChanger.transitionImagesDuringFade`、`VoxelPlatformManager.fragmentLayerName` |
| 运行时注入 | 由表现层或网络装配在运行时赋值 | 不做断言，按装配时序处理 | `ThirdPersonCamera.target`、`PlayerCharacterController.inputSpace`、`CharacterBoneFollower.headBone` |
| 运行时状态 | 未连接、玩家未生成、对象池为空、批处理、场景切换中 | 保留判空并注释原因 | `AudioPlayerManager` 的网络转发缓存、`FloatingSignboard` 的 `Camera.main`、`CharacterPresentationService` 的 `manager.isActiveAndEnabled` |

判定顺序：先看字段在自有场景或 Prefab 中是否已配置且缺失后果是否静默；再看 `Tooltip` 或注释是否已声明留空语义；两者都不成立时按必填处理。

### 2.4 允许暂缺的初始化期与生命周期路径

以下路径使用可空 `Instance` 并在调用点写明原因，不得改为 `RequiredInstance`：

- `UIManager.Report`：单例尚未完成注册时跳过上报，画布状态仍照常设置。
- `ICanvasManager.RefreshCanvaOrder`：`UIManager` 未注册时使用 `UIManager.DefaultOrder`。
- `CharacterIdSync.OnStopClient`：停止流程可能先于常驻场景管理器销毁。
- `HealthController.Dispose`：数值管理器可能先于视图销毁，已销毁时跳过退订。
- `InventoryCanvasView` 的销毁与刷新路径：`InventoryManager` 可能先于视图销毁。
- `InventoryManager.RevertAfter`：退出播放模式时 `StatsManager` 可能已先销毁。

### 2.5 订阅、退订与就绪标记

事件订阅在 `OnEnable` 中无条件执行，前提是引用已在 `Awake` 或初始化钩子中断言，因此订阅点不写"非空才订阅"。

退订与订阅成对出现在 `OnDisable` 或 `OnDestroy`。订阅是否发生由布尔就绪标记记录，关闭时按标记退订，不对资产做二次判空，示例为 `VoxelPlatformDestruction.subscribed`。

### 2.6 组件状态与协作对象

`Attack` 与 `ThirdPersonCamera` 各自持有输入读取器与运行状态，Unity 回调在组件内直接处理输入、事件、光标与姿态更新。`AttackNetworkBridge` 负责网络身份判断与命令提交，`CameraOrbitState`、`CameraCursorController`、`CameraCollisionResolver` 与 `CameraRotationMath` 分别承担相机的轨道状态、光标状态、障碍避让与旋转计算。

`VoxelPlatformRenderer` 提供平台生命周期、序列化数据与公开入口；`VoxelPlatformRuntime` 接收平台资源与烘焙数据，组合方块索引、网格构建与破坏结算。`VoxelPlatformResources` 持有平台 Transform 以及视觉、碰撞和碎块根节点，为协作对象提供资源引用，不持有平台组件。组件承担 Unity 序列化与回调边界，普通 C# 对象承载可独立复用或有明确职责的功能。

## 3. 约定与硬边界

### 3.1 禁止 `Instance?.Method()`

`?.` 不遵循 Unity 的销毁语义，销毁中的对象仍会被判定为非空；这种写法同时吞掉单例缺失。单例访问按 §2.1 的两种入口书写，`?.` 只用于纯 C# 事件与普通 C# 对象。

### 3.2 必填引用不在调用点判空

必填引用只在 §2.2 的校验点断言一次。调用点不写 `if (引用 != null)`、不写类型过滤、不写"为空就跳过"的分支。缺失时首次使用处抛出空引用，断言消息指出缺失位置。

### 3.3 断言只在编辑器与开发构建生效

`Debug.Assert` 在未定义 `UNITY_ASSERTIONS` 的发布构建中被剥离，资产校验只在编辑器与开发构建执行；发布前的检查在编辑器或开发构建中完成。`RequiredInstance` 抛出的异常不受该限制。

### 3.4 可选引用必须写明留空语义

可选引用在 `Tooltip` 或源码注释中写明留空后的行为；未写明留空语义的空引用按必填处理。可选集合只断言已配置元素，不断言容器非空。

### 3.5 `RequiredInstance` 的使用边界

必需依赖指常驻场景单例，缺失时对应功能没有替代输入，且调用不处于销毁期或初始化等待期。新增调用点先判定属于必需依赖还是允许暂缺，再选择入口；不得把允许暂缺的路径改成 `RequiredInstance`，也不得把必需依赖降级为可空判空。

### 3.6 集合容器与元素分别判定

必填集合断言容器非空与元素非空；可留空集合只断言已配置元素；元素为空一律断言，不做静默过滤。容器是否允许为空由字段语义决定，并在 `Tooltip` 或注释中写明。

### 3.7 组件唯一性不在代码里声明

`DisallowMultipleComponent` 只阻止在同一个 GameObject 上添加第二份同类组件，对跨物体的重复没有约束，也不提供全局唯一。项目里不允许同物体多份的组件很多，这条约束属于场景与 Prefab 的装配事实，代码不逐类声明，也不加运行期重复检查。

组件唯一性按两个层次处理：

- 全场景唯一：`YSingleton<T>` 子类，重复实例在 `Awake` 中停用并销毁，见 §2.1。
- 同物体唯一：由场景与 Prefab 的装配决定。多一份在多数组件上表现为回调与订阅的重复执行，例如两个 `Attack` 各订阅一次开局事件并各结算一次攻击；空标记类组件多一份没有行为差异。两种情况下约束都由装配负责。
