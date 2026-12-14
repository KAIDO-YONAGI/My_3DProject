# 项目总览

文档 ID：`PROJ-OVERVIEW`
状态：`Active`
最后核验：`2026-12-01`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](Workflow/Workflow_Guide.md#维护规则)。

## 文档内目录

- [项目定位](#项目定位)
- [当前运行链路](#当前运行链路)
- [当前工程入口](#当前工程入口)
- [代码模块地图](#代码模块地图)
- [角色表现结构](#角色表现结构)
- [角色改造边界](#角色改造边界)
- [当前网络事实](#当前网络事实)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

## 项目定位

本项目是面向 2～5 人短回合乱斗的物理派对游戏，采用 Unity 客户端、Mirror 网络框架和 KCP 专用服务器。工程具备场景引导、自动连接、玩家生成、角色表现装配、客户端位置同步和专用服务器监听链路。

## 当前运行链路

```text
InitialScene
  → InitialLoad 注册并加载 PersistentScene
  → SceneChanger 以 Additive 模式加载 MultiplayerSampleScene

专用服务器
  → NetworkManager 自动启动 Server
  → KcpTransport 在 UDP 7777 监听
  → Mirror 接收连接、Ready 和 AddPlayer
  → 在 NetworkStartPosition 创建 NetworkPlayer

编辑器或普通客户端
  → AutoStartClient 连接 127.0.0.1
  → Mirror 创建本地和远程 NetworkPlayer
  → NetworkCharacterManager 为每个网络根装配角色表现
  → 本地拥有者与远程玩家使用同一角色 Prefab
  → NetworkCharacterManager 按身份启停相机、输入、控制器和碰撞体
  → NetworkTransformReliable 上传并广播位置与旋转
```

## 当前工程入口

- `Assets/Core/Scenes/InitialScene.unity`：构建入口，加载常驻场景。
- `Assets/Core/Scenes/PersistentScene.unity`：常驻管理层，包含场景切换、网络管理、角色表现管理与单机角色。
- `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity`：玩法环境，提供地形、碰撞、光照和两个网络出生点。
- `Assets/Core/Prefabs/System/NetworkPlayer.prefab`：玩家网络根，承载网络身份、同步、物理控制器和角色编号同步。
- `Assets/Core/Prefabs/Characters/`：`CharacterRig.prefab` 保存共享骨架与相机、控制器、出生点接收逻辑，两份角色 Prefab 是它的 Variant。
- `Assets/Core/Prefabs/GamePlay/Inventory/AttackRange/`：20 个范围倍率拾取物 Prefab，乘算与加算各 10 个。
- `Assets/Core/Animations/Characters/`：每个角色一份 `AnimatorOverrideController`，替换共用动画逻辑中的片段。
- `Assets/Materials/Models/Resources/CharacterLocomotion.controller`：共用 Animator 混合树、参数和跳跃转换。
- `Assets/Core/Scripts/Networking/`：自动连接、角色编号同步和角色表现装配。
- `Assets/Core/Scripts/Character/`：输入、移动、重力与动画数据流。
- `Assets/Core/Scripts/Camera/`：第三人称相机轨道、光标、避让与转向数学。
- `Assets/Core/Scripts/Scene/`：场景加载链路、常驻场景注册与时间管理。
- `Assets/Core/Scripts/VoxelPlatform/`：平台注册、平台运行状态、烘焙、碰撞、破坏、碎块与渲染。
- `Assets/Core/Scripts/UI/`：画布管理器、焦点栈与按钮。
- `Assets/Core/Scripts/Audio/`：音频配置资产类型、播放器对象池与触发器。
- `Assets/Core/Scripts/Effects/` 管理粒子配置、命中触发与播放器对象池。
- `Assets/Core/Scripts/Gameplay/` 管理准心攻击、投掷、传送、死亡触发、漂浮标牌与快捷栏。
- `Assets/Core/Scripts/SO/`：按 `Common/`、`Scene/`、`Item/`、`Player/`、`UI/`、`Effects/`、`Platform/` 分目录存放事件通道与 ScriptableObject 数据类型。
- `Assets/Core/Scripts/Common/`：单例基类与通用枚举。
- `Assets/Plugins/Mirror/`：Mirror 96.11.2 与 KCP 源码。
- `Assets/Plugins/DynamicBone/`：骨骼跟随的第三方实现。
- `D:/Unity/Releases/3D_MultiplayerGame/`：客户端与专用服务器构建输出根目录。
- 单例访问、序列化引用校验与空值分类约定：`Architecture/Composition/Composition_Guide.md`。

## 代码模块地图

脚本按功能域划分：

```text
Assets/Core/Scripts/
├─ Audio/                  AudioPlayerManager、AudioPlayer、AudioConfigSO、AudioTriggerManager
├─ Camera/                 ThirdPersonCamera、CameraOrbitState、CameraCursorController、CameraCollisionResolver、CameraRotationMath
├─ Character/              PlayerCharacterController、PlayerSpawnPointReceiver、GameplayModule
│  ├─ Animation/           CharacterAnimator、CharacterMotion、CharacterMotionSnapshot
│  ├─ Input/               CharacterInput、CharacterInputReader
│  ├─ Movement/            CharacterMotor、CharacterMovementSettings
│  │  └─ States/           CharacterMovementStateMachine、CharacterMovementStates
│  ├─ Presentation/        CharacterBoneFollower、CharacterVisual
│  ├─ StateMachine/        HierarchicalState、HierarchicalStateMachine
│  └─ Stats/               StatsManager、HealthController、PlayerStatsModel
├─ Common/                 YSingleton、CommonEnums
├─ Effects/                ParticlePlayer、ParticlePlayerManager、ParticleTriggerManager
├─ Gameplay/               Teleport、FloatingSignboard、DeathTrigger
│  ├─ Interactions/        Attack、BarrelFlight
│  └─ Inventory/           InventoryManager、InventorySlot、InventorySlotState、InventoryCanvasView、ItemTooltip、Loot、ThrowableLoot、LootPresentation
├─ Networking/
│  ├─ Connection/            AutoStartClient、NetworkSpawnManager
│  ├─ Sync/                  CharacterIdSync、CharacterMotionSync、NetworkAudioPlayer、DestructionSync、AttackSync
│  └─ CharacterPresentation/ NetworkCharacterManager、CharacterPresentationService、EnemyFootTracker
├─ Scene/                  SceneChanger、InitialLoad、PersistentSceneRegistry、TimeManager
├─ SO/                     事件通道与 ScriptableObject 数据类型
│  ├─ Common/              VoidEventSO
│  ├─ Scene/               GameSceneSO、SceneLoadEventSO、SceneLoadedEventSO、PlayerSpawnEventSO
│  ├─ Item/                ItemSO、ThrowableItemSO、InventoryConfigSO、LootEventSO
│  ├─ Player/              PlayerStatsSO、PlayerDamagedEventSO
│  ├─ UI/                  ToggleCanvasEventSO
│  ├─ Effects/             ParticleConfigSO、ParticleEventSO、FeedbackEventSO
│  └─ Platform/            PlatformRegisterEventSO、DestructionEventSO
├─ UI/                     ICanvasManager、UIManager 与画布管理器、按钮组件
└─ VoxelPlatform/          VoxelPlatformRenderer、VoxelPlatformRuntime、VoxelPlatformResources、VoxelPlatformManager、VoxelPlatformRegister
   ├─ Baking/              VoxelPlatformSourceSync、VoxelPlatformBakeExclusion
   │  └─ Editor/            VoxelPlatformBaking、VoxelPlatformBakeObjectPool、VoxelPlatformRendererBaker
   ├─ Collision/           VoxelPlatformCollisionBuilder
   ├─ Data/                VoxelPlatformBlockTable、VoxelPlatformData
   ├─ Destruction/         VoxelPlatformDestruction、VoxelPlatformDestructionTargeting、ArenaStartTrigger、VoxelPlatformDestructionVolume
   ├─ Fragments/           VoxelPlatformFragments、FragmentBurst
   └─ Rendering/           VoxelPlatformMeshBuilder、VoxelPlatformGeometry、VoxelPlatformCombineBuffer
```

五个运动状态是独立类，集中在 `CharacterMovementStates.cs`；状态标识、上下文、状态节点基类与状态机包装集中在 `CharacterMovementStateMachine.cs`，分层状态机框架位于 `Character/StateMachine/`。

| 模块 | 实际代码或资源边界 | 当前职责 |
|---|---|---|
| `Character` | `Assets/Core/Scripts/Character/`、`Assets/Core/Scripts/Camera/`、`Assets/Core/Input/`、角色 Prefab | 输入、移动、重力、动画、本地视角和骨骼表现 |
| `Gameplay` | `Assets/Core/Scripts/Gameplay/` | 快捷栏、道具拾取与使用、准心攻击、投掷轨迹和命中结算 |
| `Effects` | `Assets/Core/Scripts/Effects/` | 命中粒子请求与播放器复用 |
| `Multiplayer` | `Assets/Core/Scripts/Networking/`、Mirror 组件、服务器构建 | 自动连接、玩家身份、角色编号、表现装配、同步协议和专用服务器 |
| `Scene` | `Assets/Core/Scenes/`、`Assets/Core/SO/`、`Assets/Core/Scripts/Scene/`、`Assets/Core/Scripts/VoxelPlatform/` | 场景引导、常驻层、玩法层、加载链路、表现模式切换和体素平台 |
| `Project` | `ProjectSettings/`、`Packages/`、Prefab、Addressables 配置 | Unity 配置、包依赖、资产布局、组件序列化和构建产物 |
| `Workflow` | `Y_MultipleAgentWorkflow/` | 权威文档路由、功能域租约和维护规则 |

## 角色表现结构

`NetworkPlayer` 是稳定的网络根。服务器为每个连接生成一个网络根，客户端根据 `CharacterIdSync.characterId` 从 `NetworkCharacterManager.characters` 选择一份完整角色 Prefab。

- 单机角色、联机本地角色和远程角色共用同一角色 Prefab。
- 两份角色 Prefab 是 `Assets/Core/Prefabs/Characters/CharacterRig.prefab` 的 Variant，相机、控制器与出生点接收逻辑只在 `CharacterRig` 维护一份。
- `NetworkCharacterManager` 只在运行时实例化选中的完整 Prefab，并按身份启停相机、输入、视觉子对象上的移动控制器和 `CharacterController`。
- 网络根上的组件负责联机运动和碰撞，视觉子对象保留模型、Animator、相机和角色配置。
- 本地相机绑定到网络根的 `PlayerCharacterController.inputSpace`。
- 远程表现不启用相机、音频监听器和本地输入。
- 网络 Transform、角色控制器和同步职责位于 `NetworkPlayer` 根节点，不向视觉子预制件添加网络同步组件。
- 连接完成后，场景里的单机角色由 `NetworkCharacterManager` 收起，活动角色数量与 Mirror 玩家数量一致。

## 角色改造边界

本地采用“代码状态机 + 状态内动画混合”：代码维护 `Idle`、`Run`、`Sprint`、`Rising`、`Falling`，Animator 保留原 Grounded 内 Idle/Run/Sprint 与方向混合，上升和下降继续共用既有 Jump 素材。`CharacterMotor` 每帧只执行一次位移，保留既有加减速、空中控制、相机参考方向与重力积分顺序。

远程动画入口使用 Idle。运动状态、局部方向和动画权重的上行同步字段与约束见 `Multiplayer/Sync_Protocol.md` 的「运动表现」一节。

## 当前网络事实

- Transport 为 `kcp2k.KcpTransport`，使用 UDP `7777`。
- Mirror 的 `onlineScene` 为空，玩法场景由 `SceneChanger` 加载。
- `autoCreatePlayer=true`，出生点选择模式为 `Random`，出生点位于玩法场景。
- `NetworkTransformReliable.SyncDirection=ClientToServer`。
- `CharacterIdSync` 使用 `SyncVar characterId` 和 `Command CmdSetCharacter`。
- `AutoStartClient` 连接 `127.0.0.1`，断开后每 3 秒重试。
- 客户端和服务器使用相同的网络组件布局与序列化字段。

详细配置见 `Project/Mirror_KCP_Config.md`。
