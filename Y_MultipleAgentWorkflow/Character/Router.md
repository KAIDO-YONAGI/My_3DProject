# Character 知识域路由

文档 ID：`BUS-CHARACTER`
状态：`Active`
维护计数：`1/5`
最后更新：`2026-12-14`

## 维护规则

任务路由、权威文档或职责边界变化时更新本文，详细文档索引在所属功能域 Router 就近维护。证据记录在[开发日志](DeveloperLog.md)；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

## 任务路由

| 任务 | 权威文档 |
|---|---|
| 客户端启动、输入、移动、动画、本地相机 | `Character_Guide.md` |
| 角色运动算法和输入数据流 | `Character_Guide.md`，并读取 `Assets/Core/Scripts/Character/` |
| Animator 混合树、跳跃转换与角色 Override Controller | `Character_Guide.md`、`../Project/Project_Guide.md`，并读取 `Assets/Materials/Models/Resources/CharacterLocomotion.controller` 与 `Assets/Core/Animations/Characters/` |
| Idle、Run、Sprint、Rising、Falling、状态机与状态内混合 | `Character_Guide.md`，并读取 `Assets/Core/Scripts/Character/Movement/States/` |
| 分层状态机框架、层级状态节点与状态生命周期钩子 | `Character_Guide.md`、`../Project/Project_Guide.md`，并读取 `Assets/Core/Scripts/Character/StateMachine/` 与 `Assets/Tests/Editor/HierarchicalStateMachineTests.cs` |
| 输入资产、动作表、相机朝向参数与光标规则 | `Character_Guide.md`，并读取 `Assets/Core/Input/` |
| 准心攻击、相机射线与方块破坏交互 | `Character_Guide.md`，并读取 `Assets/Core/Scripts/Gameplay/Interactions/`、`Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab` 与 `Assets/Core/Scripts/VoxelPlatform/Destruction/` |
| 攻击与相机组件的实例归属、输入生命周期与状态延续 | `Character_Guide.md`、`../Architecture/Composition/Composition_Guide.md`，并读取 `Assets/Core/Scripts/Gameplay/Interactions/` 与 `Assets/Core/Scripts/Camera/` |
| 玩家生命值、伤害、死亡与数值配置 | `Character_Guide.md`，并读取 `Assets/Core/Scripts/Character/Stats/`、`Assets/Core/SO/Stats/PlayerStats.asset` 与 `Assets/Core/SO/Events/PlayerDamagedEvent.asset` |
| 起跳、跑步、受伤音效发布与本地玩法模块发声 | `Character_Guide.md`，并读取 `Assets/Core/Scripts/Character/Presentation/CharacterAudioEmitter.cs` 与 `Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab` |
| 攻击范围倍率、乘算与加算拾取物 | `Character_Guide.md`、`../Project/Project_Guide.md`，并读取 `Assets/Core/Scripts/Gameplay/Inventory/` 与 `Assets/Core/Scripts/Character/Stats/` |
| 相机组件、轨道状态、世界姿态、最终候选避让与转向积分 | `Character_Guide.md`，并读取 `Assets/Core/Scripts/Camera/` 与相机回归测试 |
| 本地攻击距离、命中层与破坏半径配置 | `Character_Guide.md`、`../Scene/Scene_Guide.md`，并读取 `Assets/Core/Scenes/PersistentScene.unity` 的 `VoxelPlatformDestruction` |
| 角色模型、动画素材与相机 Prefab | `Character_Guide.md`，并读取 `Assets/Materials/Models/`、`Assets/Core/Animations/Characters/` 与 `Assets/Core/Prefabs/Characters/` |
| 嘴部下移、面部蒙皮、Humanoid Jaw 与 Avatar 映射 | `Character_Guide.md`、`../Project/Project_Guide.md`，并核对模型导入配置与完整角色 Prefab |
| 学园之星裙摆摆动、DynamicBone 与大腿穿模 | `../Project/Project_Guide.md`，并核对完整角色 Prefab 与 `Assets/Plugins/DynamicBone/` |
| Mirror 本地玩家归属与玩家网络行为 | `../Multiplayer/Multiplayer_Guide.md` |
| 场景加载与单机联机表现切换 | `../Scene/Scene_Guide.md` |
| 工程版本、包与 Build Settings | `../Project/Project_Guide.md` |
| 角色与音频组件的必填引用校验、Awake 断言与单例访问 | `../Architecture/Composition/Composition_Guide.md` |

## 下级导航

| 子类 | Router |
|---|---|
| 无 | 无 |

## 主要证据路径

- `Assets/Core/Scripts/Character/`
- `Assets/Core/Scripts/Character/PlayerCharacterController.cs`
- `Assets/Core/Scripts/Character/Movement/States/`
- `Assets/Core/Scripts/Character/StateMachine/`
- `Assets/Core/Scripts/Character/Stats/`
- `Assets/Core/Scripts/Character/Presentation/CharacterAudioEmitter.cs`
- `Assets/Core/Scripts/Gameplay/Interactions/`
- `Assets/Core/Scripts/VoxelPlatform/Destruction/`
- `Assets/Core/Scripts/UI/GameOverCanvas.cs`
- `Assets/Tests/Editor/CharacterMovementStateMachineTests.cs`
- `Assets/Tests/Editor/HierarchicalStateMachineTests.cs`
- `Assets/Tests/Editor/CharacterUpdateLoopTests.cs`
- `Assets/Materials/Models/Resources/CharacterLocomotion.controller`
- `Assets/Core/Animations/Characters/`
- `Assets/Core/Scripts/Camera/`
- `Assets/Core/Input/`
- `Assets/Tests/PlayMode/Camera/`
- `Assets/Core/Prefabs/Characters/`
- `Assets/Core/Prefabs/Characters/CharacterRig.prefab`
- `Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab`
- `Assets/Materials/Models/Character/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`

## 并发资源

- `workflow:Character`
- `path:Assets/Core/Scripts/Character`
- `path:Assets/Core/Scripts/Character/Stats`
- `path:Assets/Materials/Models/Resources/CharacterLocomotion.controller`
- `path:Assets/Core/Animations/Characters`
- `path:Assets/Core/Scripts/Character/StateMachine`
- `path:Assets/Core/Scripts/Camera`
- `path:Assets/Core/Input`
- `path:Assets/Plugins/DynamicBone`
- `path:Assets/Core/Prefabs/Characters`
- `path:Assets/Materials/Models/Character/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`

## 能力边界

维护角色输入、运动状态机与分层状态机框架、动画混合、本地相机、准心攻击与骨骼表现，以及攻击和相机组件的输入、状态归属与生命周期。平台结算与资源归属见 `../Scene/Scene_Guide.md`、`../Project/Project_Guide.md`；网络同步协议见 `../Multiplayer/Sync_Protocol.md`。
