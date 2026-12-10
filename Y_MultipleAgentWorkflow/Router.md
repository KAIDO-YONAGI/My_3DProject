# My_3DProject 权威文档路由

文档 ID：`ROOT-ROUTER`
状态：`Active`
最后核验：`2026-12-10`

## 维护规则

任务路由、权威文档或职责边界变化时更新本文，详细文档索引在所属功能域 Router 就近维护。证据记录在[开发日志](DeveloperLog.md)；计数与维护周期遵循[工作流维护规则](Workflow/Workflow_Guide.md#维护规则)。

### 维护

只有成功且实质影响业务实现的任务才增加对应功能域的维护计数。只读分析、租约操作和纯文档维护不计数。计数达到 `5/5` 时，根据实际项目状态复核权威文档并重置计数。

本目录是项目权威文档入口。项目知识按功能域拆分为 `Character`、`Multiplayer`、`Scene`、`Project`，`Workflow` 管理文档路由与并发租约。工程当前事实以实际代码、资源、运行结果和本目录 Guide 为准。

编写准则与行为细则见 `RULES.md`。权威文档不是垃圾场，新增内容一律服从该准则。

## 工作方式

1. 在本文档确定功能域。
2. 阅读 `Workflow/Concurrency_Guide.md`。
3. 轻量只读定位完成后，在详细分析、子代理、修改或状态变更前，使用 `Workflow/Scripts/WorkingAgent.ps1` 申请精确租约。
4. 先读被路由 Guide 的文档内目录，再读相关章节与必要证据；需要日志时只定位最近一天或两天的相关条目，禁止整份日志载入上下文。
5. 成功、失败或取消时释放租约。

跨功能域任务同时读取所有受影响入口。

## 权威顺序

1. 用户最新明确要求。
2. 实际代码、资源、运行结果和可复现验证。
3. 对应功能域的 Guide。
4. 对应功能域的 Router。
5. DeveloperLog。
6. `AGENTS.md`、`CLAUDE.md`、Skills 等入口与通用规则。

文档与实现不一致时，以实现和验证结果为准，并在任务结束前更新受影响的 Guide。

## 项目验证

`ProjectValidationMode=None`。工作流不自动推断项目级构建、启动、测试和部署命令。任务中实际完成的验证作为工程证据。

## 功能域路由

| 触发词或目标 | 必读文档 |
|---|---|
| 回答规则、语言、文档编写、代码修改边界 | `RULES.md` |
| 项目定位、当前架构、联机链路、实施边界 | `Project_Overview.md` |
| 玩家输入、角色移动、状态机、动画和本地相机 | `Character/Character_Guide.md` |
| 角色模型、动画素材与相机 Prefab | `Character/Character_Guide.md`、`Project/Project_Guide.md` |
| Mirror、KCP、NetworkManager、自动连接、玩家网络组件 | `Multiplayer/Multiplayer_Guide.md` |
| 客户端与服务器消息边界、同步字段和兼容规则 | `Multiplayer/Sync_Protocol.md` |
| 运动表现快照设计 | `Multiplayer/Sync_Protocol.md` |
| 专用服务器启动、Headless 构建、监听和部署 | `Multiplayer/Dedicated_Server.md` |
| 场景列表、场景职责、加载链路和表现模式切换 | `Scene/Scene_Guide.md` |
| Unity 版本、Packages、Addressables、Player Settings 和 Prefab | `Project/Project_Guide.md` |
| Blender、经典石材、不规则预切 Cube、粒子资源与预览 | `Project/Project_Guide.md`、`Scene/Scene_Guide.md` |
| Mirror 参数、玩家 Prefab、联机验证和构建产物 | `Project/Mirror_KCP_Config.md` |
| 路由、租约、维护周期、文档分类 | `Workflow/Workflow_Guide.md`、`Workflow/Concurrency_Guide.md` |
| 单例、序列化引用校验、空值分类、Awake 断言、初始化顺序、组件状态与协作对象、组件唯一性 | `Architecture/Router.md` |

## 功能域导航

| 功能域 | Router |
|---|---|
| `Architecture` | `Architecture\Router.md` |
| `Character` | `Character\Router.md` |
| `Multiplayer` | `Multiplayer\Router.md` |
| `Scene` | `Scene\Router.md` |
| `Project` | `Project\Router.md` |
| `Workflow` | `Workflow\Router.md` |

## 当前实现入口

- 初始场景：`Assets/Core/Scenes/InitialScene.unity`。
- 常驻场景：`Assets/Core/Scenes/PersistentScene.unity`。
- 玩法场景：`Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity`、`Assets/Core/Scenes/TestScenes/MultiplayerSampleScene 1.unity`。
- 场景框架：`Assets/Core/Scripts/Scene/`。
- 网络玩家 Prefab：`Assets/Core/Prefabs/System/NetworkPlayer.prefab`。
- Mirror/KCP、自动连接、玩家生成、同步方向和构建事实：`Project/Mirror_KCP_Config.md`。

