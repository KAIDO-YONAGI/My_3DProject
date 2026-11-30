# Scene 知识域路由

文档 ID：`BUS-SCENE`
状态：`Active`
维护计数：`0/5`
最后更新：`2026-11-30`

## 维护规则

任务路由、权威文档或职责边界变化时更新本文，详细文档索引在所属功能域 Router 就近维护。证据记录在[开发日志](DeveloperLog.md)；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

## 任务路由

| 任务 | 权威文档 |
|---|---|
| 场景列表与场景职责 | `Scene_Guide.md` |
| 场景引导、常驻层与玩法层加载链路 | `Scene_Guide.md`，并读取 `Assets/Core/Scripts/Scene/` |
| 常驻玩法服务装配、攻击与相机实例上下文 | `Scene_Guide.md`、`../Character/Character_Guide.md`，并读取 `Assets/Core/Scripts/Gameplay/` 与 `Assets/Core/Scenes/PersistentScene.unity` |
| 单机与联机表现切换、角色与相机收拢 | `Scene_Guide.md` |
| 场景配置资产与初始位置 | `Scene_Guide.md`，并读取 `Assets/Core/SO/` |
| MinecraftClassicPreview、经典石材预览、不规则碎块展开与粒子样本 | `Scene_Guide.md`、`../Project/Project_Guide.md` |
| MinecraftClassicPlatform、独立平台根对象、烘焙外表面、合并碰撞、纯碎块 Prefab 与碎块实例池 | `Scene_Guide.md`、`../Project/Project_Guide.md` |
| 平台注册、同步破坏服务、平台运行状态与本地攻击配置 | `Scene_Guide.md`、`../Project/Project_Guide.md`，并读取 `Assets/Core/Scripts/VoxelPlatform/` 与 `Assets/Core/Scenes/PersistentScene.unity` |
| 平台场景转换、独立布局与碎块表现接入 | `Scene_Guide.md`、`../Project/Project_Guide.md`；操作示例见 `../../docs/VoxelPlatformRenderer.md` |
| 第一层中央平台编辑、独立 Cube 与排除烘焙 | `Scene_Guide.md`、`../Project/Project_Guide.md`；操作示例见 `../../docs/VoxelPlatformRenderer.md` |
| 角色模型与动画配置 | `../Character/Character_Guide.md` |
| 玩家生成与网络身份 | `../Multiplayer/Multiplayer_Guide.md` |
| Unity 版本与 Build Settings 配置 | `../Project/Project_Guide.md` |
| 场景组件的必填引用校验、Awake 断言与单例访问 | `../Architecture/Composition/Composition_Guide.md` |

## 下级导航

| 子类 | Router |
|---|---|
| 无 | 无 |

## 主要证据路径

- `Assets/Core/Scenes/InitialScene.unity`
- `Assets/Core/Scenes/PersistentScene.unity`
- `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity`
- `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene 1.unity`
- `Assets/Core/Scenes/TestScenes/MinecraftClassicPreview.unity`
- `Assets/Core/Scenes/VoxelArena.unity`
- `Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs`
- `Assets/Core/Scripts/VoxelPlatform/Destruction/`
- `Assets/Core/Scripts/VoxelPlatform/Runtime/`
- `Assets/Core/Scripts/Gameplay/`
- `Assets/Core/Scripts/Scene/`
- `Assets/Core/SO/`
- `Assets/Core/Prefabs/Characters/`
- `Assets/Terrain/`
- `ProjectSettings/EditorBuildSettings.asset`

## 并发资源

- `workflow:Scene`
- `path:Assets/Core/Scenes`
- `path:Assets/Core/SO`
- `path:Assets/Core/Scripts/Scene`
- `path:Assets/Terrain`

## 能力边界

维护场景引导、常驻层与玩法层职责、场景加载与卸载链路、资源预览场景，以及单机与联机两种表现模式的切换规则。
