# Multiplayer 知识域路由

文档 ID：`BUS-MULTIPLAYER`
状态：`Active`
维护计数：`2/5`
最后更新：`2026-12-14`

## 维护规则

任务路由、权威文档或职责边界变化时更新本文，详细文档索引在所属功能域 Router 就近维护。证据记录在[开发日志](DeveloperLog.md)；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

## 任务路由

| 任务 | 权威文档 |
|---|---|
| Mirror 组件、连接、自动连接、玩家网络行为与音频请求转发 | `Multiplayer_Guide.md`、`Sync_Protocol.md` |
| 破坏请求上行、服务器转发、远端结算与表现事件 | `Multiplayer_Guide.md`、`Sync_Protocol.md` |
| 客户端与服务器消息边界、同步字段和兼容规则 | `Sync_Protocol.md` |
| 专用服务器启动、Headless 构建、监听和部署 | `Dedicated_Server.md` |
| KCP 参数、NetworkManager、玩家 Prefab 与构建 | `../Project/Mirror_KCP_Config.md` |
| 客户端输入和角色移动 | `../Character/Character_Guide.md` |
| 角色模型装配与相机归属 | `../Scene/Scene_Guide.md` |
| 自下向上观察敌方、红色三角形与脚底示踪 | `Multiplayer_Guide.md`、`../Project/Project_Guide.md`，并读取 `Assets/Core/Scripts/Networking/CharacterPresentation/EnemyFootTracker.cs` |
| 场景列表与 Build Settings | `../Scene/Scene_Guide.md` |
| 网络组件的必填引用校验、Awake 断言与必需单例访问 | `../Architecture/Composition/Composition_Guide.md` |

## 下级导航

| 子类 | Router |
|---|---|
| 无 | 无 |

## 主要证据路径

- `Assets/Core/Scripts/Networking/`
- `Assets/Core/Prefabs/System/NetworkPlayer.prefab`
- `Assets/Core/Scenes/PersistentScene.unity`
- `Assets/Core/Prefabs/Characters/`
- `Assets/Plugins/Mirror/`
- `Assets/Tests/PlayMode/Networking/`

## 并发资源

- `workflow:Multiplayer`
- `path:Assets/Core/Scripts/Networking`
- `path:Assets/Core/Prefabs/System/NetworkPlayer.prefab`
- `path:Assets/Core/Scenes/PersistentScene.unity`
- `path:Assets/Plugins/Mirror`

## 能力边界

维护 Mirror 连接与玩家生成、角色编号同步、变换同步边界和专用服务器运行。运动表现状态的网络同步线格式与约束记录在 `Sync_Protocol.md` 的「运动表现」一节。
