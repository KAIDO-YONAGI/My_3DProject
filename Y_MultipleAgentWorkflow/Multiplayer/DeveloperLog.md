# Multiplayer 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-12-14：命中音效本地播放与音频事件来源

- `Sync_Protocol.md` 的「音频事件」补充：`BarrelExplosion`、`RockBroken` 与 `PickUp` 由各自客户端就地播放，不进入 `NetworkAudioPlayer`；起跳、跑步与受伤请求由本地玩家的 `CharacterAudioEmitter` 发布并沿用既有转发链路。网络线格式未变。
- 维护计数保持 `2/5`。本条只同步文档，音频转发策略的代码归 Project 域。

## 2026-12-14：投掷快照与命中同步

- `Assets/Core/Scripts/Networking/Sync/DestructionSync.cs` 按身份和编号重播飞行，使用 `Assets/Core/Scripts/SO/DestructionEventSO.cs` 中的命中载荷发布表现。
- Unity PlayMode 任务 `a54f397cbdb944c9a0222795b3d7bb8d` 中的 `RemoteFlightIgnoresTriggersAndUsesPacketEvenWithoutPlatform` 覆盖远端碰撞禁用、平台缺失和重复消息。
- 维护计数：`1/5 → 2/5`。

## 2026-12-10：脚底示踪组件迁入玩法模块

- `EnemyFootTracker` 与箭头子对象 `EnemyFootArrow` 从 `NetworkPlayer.prefab` 根节点移入内嵌的 `NetworkGamePlayModule.prefab`；网络根保持 `Transform`、`NetworkIdentity`、`NetworkTransformReliable`、`CharacterController`、`PlayerCharacterController`、`CharacterIdSync`、`CharacterMotionSync`、`PlayerSpawnPointReceiver` 共 8 个组件。依据：`Assets/Core/Prefabs/NetworkPlayer.prefab:10`、`Assets/Core/Prefabs/NetworkGamePlayModule.prefab:89`。
- `EnemyFootTracker` 不再序列化角色碰撞体，`Awake` 从父层读取 `NetworkIdentity` 与 `CharacterController`；箭头视觉与渲染器仍由模块内引用提供。依据：`Assets/Core/Scripts/Networking/CharacterPresentation/EnemyFootTracker.cs:22`、`:24`。
- 测试同步：`RangeLootTests.GameplayModuleWiresTheArrowTipToTheFootOrigin` 改为校验 `NetworkGamePlayModule.prefab` 内的示踪组件与箭头锚点，并校验网络根不再持有该组件（`Assets/Tests/Editor/RangeLootTests.cs:86`）；`AttackServiceBehaviourTests` 不再注入 `targetController`（`Assets/Tests/PlayMode/Camera/AttackServiceBehaviourTests.cs:277`）。
- 文档同步：`Multiplayer_Guide.md` 的组件清单、`NetworkPlayer.prefab` 条目与装配边界，`Sync_Protocol.md` 的组件布局。
- 验证：文件变更后 Unity 2022.3.62f3 重新编译 `Assembly-CSharp`、`Core.EditorTests` 与 `Core.Camera.PlayModeTests`，`Editor.log` 无 `error CS`；两个 Prefab 重新导入无报错，内部锚点无重复，本地 fileID 引用全部可解析。未运行 EditMode 与 PlayMode 测试。
- 维护计数：`1/5 → 2/5`。

## 2026-12-10：敌方脚底箭头与实际范围半径

- `NetworkPlayer` 挂载 `EnemyFootTracker`，敌方高于本地玩家且脚底进入相机视口时显示红色三角形。箭头尖端锚定角色碰撞体底部，保持屏幕尺寸，专用材质使用恒通过深度检测显示平台遮挡后的标记。依据：`Assets/Core/Scripts/Networking/CharacterPresentation/EnemyFootTracker.cs:7`、`Assets/Core/Shaders/EnemyTrackingArrow.shader:12`。
- 本地攻击将玩家范围倍率计算进 `AttackRequestPack.Radius`，远端按载荷中的实际半径复算。依据：`Assets/Core/Scripts/Gameplay/Interactions/Attack.cs:103`、`:126`。
- 验证记录为 `Tools/RangeLoot/validation.json`，Host 用例覆盖从下方观察、从上方观察、相机背后目标与箭头脚底锚点。
- 维护计数：`0/5 → 1/5`。

## 2026-12-10：破坏同步类改名与攻击载荷改为方块位置键

- 改名：`NetworkDestructionManager` 改为 `DestructionSync`（`Assets/Core/Scripts/Networking/Sync/DestructionSync.cs:9`），`AttackNetworkBridge` 改为 `AttackSync`（`AttackSync.cs:8`）；`Attack` 持有 `AttackSync` 实例（`Assets/Core/Scripts/Gameplay/Interactions/Attack.cs:37`）。
- 载荷：`AttackRequestPack.PlatformLocalBlockCenter`（`Vector3`）改为 `PlatformLocalBlockKey`（`Vector3Int`，`Assets/Core/Scripts/SO/DestructionEventSO.cs:16`）；`AttackResult.PlatformLocalBlockKey` 保存命中方块的位置键（`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:304`）。
- 远端结算改走 `DestroyAtKey`（`DestructionSync.cs:24`、`VoxelPlatformDestruction.cs:131`），浮点中心不再跨端传输；`DestroyAt` 保留坐标入口，结果里的键由同一坐标量化得到（`VoxelPlatformDestruction.cs:123`、`:125`）。
- `AttackSync` 缓存玩家根的 `NetworkIdentity`，按 `NetworkClient.localPlayer` 缓存玩家层级内的 `DestructionSync`，本地判定与 Ready 校验时机不变（`AttackSync.cs:17`、`:23`、`:41`、`:44`）。
- 同步字段类型由 `Vector3` 改为 `Vector3Int`，客户端与服务器需同时重新构建部署。
- 文档同步：`Sync_Protocol.md` 的破坏事件载荷与字段说明、`Multiplayer_Guide.md` 的组件清单与攻击链路、`docs/Mirror常用API.md` 的 `AttackSync` 与 `DestructionSync` 锚点按当前实现改写。
- 验证：未运行 Unity 编译与 PlayMode 网络测试。
- 维护计数：`4/5 → 5/5`，本轮复核 `Multiplayer_Guide.md` 与 `Sync_Protocol.md` 后归零为 `0/5`。

## 2026-12-01：Multiplayer 文档按控制器迁移与攻击链路现状复核

- 角色控制器由 `Assets/Core/Scripts/Character/Control/PlayerCharacterController.cs` 移至 `Assets/Core/Scripts/Character/PlayerCharacterController.cs`，命名空间由 `Core.Scripts.Character.Control` 改为 `Core.Scripts.Character`，`Control/` 目录删除。`CharacterIdSync` 与 `CharacterMotionSync` 只调整了对应的 `using`。依据：`Assets/Core/Scripts/Character/PlayerCharacterController.cs:7`、`Assets/Core/Scripts/Networking/Sync/CharacterIdSync.cs:1`、`Assets/Core/Scripts/Networking/Sync/CharacterMotionSync.cs:1`。
- `AttackService` 与 `CameraService` 已删除，引用检索只在测试类名 `AttackServiceBehaviourTests` 中命中。`Attack` 自己持有 `CharacterInputReader`、`AttackNetworkBridge` 与攻击拒绝状态，输入读取、事件订阅、本地破坏提交和表现事件发布都在组件回调内完成。依据：`Assets/Core/Scripts/Character/Interactions/Attack.cs:35`、`:37`、`:39`、`:126`。
- `Attack` 经 `AttackNetworkBridge.SubmitNetworkAttack` 提交 `CommandAttack`；桥接器缓存玩家根的 `NetworkIdentity`，按 `NetworkClient.localPlayer` 缓存 `NetworkDestructionManager`，并校验本地玩家与客户端 Ready。依据：`Assets/Core/Scripts/Character/Interactions/AttackNetworkBridge.cs:28`、`:42`、`:45`。
- `CameraService` 的职责回到 `ThirdPersonCamera` 自身，输入、轨道、光标与避让对象是组件私有字段。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:84`、`:86`、`:88`、`:90`。
- 网络同步协议、消息字段与两个同步组件的发送内容未变，本轮只更正引用当前实现的描述：`Multiplayer_Guide.md` 的角色装配边界目录改为 `Character/`，攻击与音频接线改按组件与桥接器描述；`Sync_Protocol.md` 的本地破坏入口改为 `DestroyFromAim`，运动表现删除 `remoteTimeline` 采样与缓冲容量表述。
- `Assets/Core/Prefabs/NetworkManager.prefab` 不在版本库中（`git ls-files` 无此文件），Mirror `NetworkManager`、`NetworkManagerHUD`、`KcpTransport` 与 `AutoStartClient` 位于 `Assets/Core/Scenes/PersistentScene.unity` 的 `Managers/NetworkManager` 节点；`NetworkStartPosition` 的两个实例位于玩法场景 `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity:788`、`:832`。上述内容已同步到 `Multiplayer_Guide.md`、`Dedicated_Server.md` 与 `Router.md`。
- 验证：逐条对照当前源码、场景 YAML、Prefab 与 `git status`；未运行编译与 PlayMode 测试。
- 文档与计数：本轮为纯文档与注释维护，不改变业务实现，Multiplayer 维护计数保持 `4/5`。

## 2026-11-19：修复 CharacterMotionSync 初始 Spawn 反序列化字节数不一致

- 现象：玩家 Spawn 时 Console 报 `NetworkPlayer(Clone) (netId=1/2): CharacterMotionSync OnDeserialize size mismatch. It read 0 bytes ... 00 vs. 0D`。
- 根因：`CharacterMotionSync.OnDeserialize` 在读取线格式字段之前执行 `if (isOwned) return;`。Mirror 在 `NetworkClient.ApplySpawnPayload` 中先设置 `identity.isOwned = message.isOwner`（`Assets/Plugins/Mirror/Core/NetworkClient.cs:1164`）再反序列化初始状态（同文件 :1186），本地拥有者因此跳过 13 字节读取（`byte` + `Vector2` + `float`），与服务器 `OnSerialize` 写入的 13 字节不一致。
- 修复：`OnDeserialize` 先按线格式读完运动状态、局部方向和动画权重三个字段，再对本地拥有者丢弃快照，读取字节数与写入保持一致。
- 验证：以 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 编译 `Assembly-CSharp` 源集，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；未运行 PlayMode 网络测试。
- 文档与计数：`Sync_Protocol.md` 的「运动表现」补充拥有者读取规则；Multiplayer 维护计数 `3/5 → 4/5`。

## 2026-11-19：网络玩家组件拆入 NetworkGamePlayModule 预制件

- `NetworkPlayer.prefab` 根节点不再承载 `NetworkAudioPlayer` 与 `NetworkBlastManager`，两者移入根节点下嵌套的 `NetworkGamePlayModule.prefab`；模块在 NetworkPlayer 中通过 `m_RemovedComponents` 移除自带的 `NetworkIdentity`，网络身份与同步仍由根节点提供。
- `Attack` 移入独立的 `GamePlayModule.prefab`。角色装配链路停用视觉实例内的单机模块副本，并通过 `NetworkCharacterManager.gameplayModulePrefab` 只为本地拥有者实例化玩家根上的 `GamePlayModule` 并绑定输入相机；远程角色不装配。
- `Attack` 与 `AudioPlayerManager` 查找网络组件改为 `GetComponentInChildren`，以适配网络组件位于 `NetworkGamePlayModule` 子对象。
- 验证：以 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 编译 `Assembly-CSharp` 源集，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；`NetworkPlayer.prefab`、`GamePlayModule.prefab`、`NetworkGamePlayModule.prefab` 与两份完整角色 Prefab 锚点无重复。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Multiplayer_Guide.md` 当前组件与角色装配、`Sync_Protocol.md` 兼容性规则、`Project_Guide.md` 玩家 Prefab 组件清单同步；Multiplayer 维护计数 `2/5 → 3/5`。

## 2026-11-16：网络组件的必填引用与必需单例访问

- `CharacterMotionSync` 在 `Awake` 断言同物体 `PlayerCharacterController`；`NetworkBlastManager.blastEvent` 改为断言。
- `CharacterIdSync` 的服务器初始化、默认编号上报、角色请求与装配路径改用 `NetworkCharacterManager.RequiredInstance`，`OnStopClient` 保留允许暂缺的 `Instance` 判空并注明原因；`NetworkAudioPlayer` 改用 `AudioPlayerManager.RequiredInstance`。
- 验证：`Assembly-CSharp` 以 Unity 2022.3.62f3 的 Roslyn 编译，退出码 `0`；`NetworkPlayer.prefab` 中 `CharacterMotionSync` 与 `PlayerCharacterController` 位于同一根对象，`blastEvent` 引用非空。未运行网络 PlayMode 测试。
- 文档与计数：复核 `Multiplayer_Guide.md` 的当前组件与源码字段说明章节，结论为 `reviewed-no-change`。Multiplayer 维护计数达到 `5/5` 后复核并重置为 `0/5`，本次计入 `1/5`。

## 2026-10-27：由音频管理器统一分发音效请求

- `FeedbackEventSO` 保留为模块间音效请求入口，载荷改为 `AudioRequest`，包含音效类型和可选世界位置。
- `AudioPlayerManager` 成为唯一事件订阅者，统一负责本地播放和联网请求转交；`NetworkAudioPlayer` 移除事件订阅生命周期，只处理本地拥有者 Ready 校验、Command 和排除拥有者的 ClientRpc。
- `NetworkPlayer.prefab` 移除网络音频组件上的事件资产引用，`PersistentScene` 将事件资产配置给 `AudioPlayerManager`。
- 验证：静态核对事件调用点、Prefab/场景序列化字段和协议文档；未运行 Unity 编译或测试。
- 计数：`1/5 → 2/5`。

## 2026-10-16：网络音频播放与网络脚本目录收敛

- `NetworkAudioPlayer` 是 `NetworkBehaviour`，挂在网络玩家根节点，仅由本地玩家订阅 `FeedbackEventSO`，反馈因此能区分来源玩家。
- 网络脚本目录由 `Connection/`、`Character/Sync/`、`Character/Presentation/` 收敛为 `Connection/`、`Sync/` 与 `CharacterPresentation/`，命名空间同步为 `Core.Scripts.Networking.Connection`、`Core.Scripts.Networking.Sync` 与 `Core.Scripts.Networking.CharacterPresentation`。`Sync/` 收纳角色编号、运动与音频三类同步组件。
- 复核：`Assets/Core/Scripts/Networking/` 的实际脚本与本域 Guide 的组件清单、`Sync_Protocol.md` 的协议分层一致，旧标识符只保留在历史记录中。
- 计数：`4/5 → 5/5`，达到阈值并完成复核，重置为 `0/5`。

## 2026-10-14：Networking 脚本按职责分层并重命名

- 目录重组：`Assets/Core/Scripts/Networking/` 的 6 个脚本由平铺改为 `Connection/`、`Character/Sync/`、`Character/Presentation/` 三层存放，脚本与 `.meta` 成对移动，四个受跟踪脚本的 GUID 保持不变。
- 重命名：`NetworkCharacterSync` 为 `CharacterIdSync`，`NetworkCharacterMovementSync` 为 `CharacterMotionSync`，`NetworkCharacterPresentationService` 为 `CharacterPresentationService`，`CharacterPresentation` 为 `CharacterPresentationState`；`AutoStartClient` 与 `NetworkCharacterManager` 名称不变。
- 命名空间跟随目录：`Core.Scripts.Networking.Connection`、`Core.Scripts.Networking.Character.Sync`、`Core.Scripts.Networking.Character.Presentation`。
- 调用方同步：`CharacterSelectButton` 的 `using` 指向表现命名空间；`NetworkCharacterPresentationTests` 的类型名字符串与全限定名映射同步更新。
- 文档同步：`Project_Overview.md` 代码模块地图、`Multiplayer_Guide.md`、`Sync_Protocol.md`、`Dedicated_Server.md`、`Project_Guide.md`、`Mirror_KCP_Config.md`、`Character_Guide.md`、`README.md`、`StateMachine/README.md` 与 `docs/开发计划/联机系统教学/` 的标识符与路径已更新。
- 验证：全仓检索旧类名与旧路径，运行时代码、测试与权威文档无残留。
- 计数：`2/5 → 3/5`。

## 2026-10-11：客户端启动上报默认角色编号

- 默认编号来源由服务器单方配置改为客户端本机配置：`NetworkCharacterSync.OnStartLocalPlayer` 新增 `ReportLocalDefaultCharacter`，读取本机 `NetworkCharacterManager.defaultCharacterId` 并经现有 `CommandSetCharacter` 上行一次；`OnStartServer` 写入的服务器默认编号作为客户端未上报或上报编号无效时的兜底值。
- 上报前置条件为本机已连接服务器且该对象为本机玩家，组件测试与纯服务器不产生 `Command` 调用。
- `CommandSetCharacter` 拒收未通过校验的编号时输出 `Debug.LogWarning`，日志包含上报编号与服务器保留编号。
- 表现路径不变：服务器写入 `characterId` 后仍由 SyncVar hook 与启动回调驱动客户端装配；上报值与服务器默认值不同时客户端替换一次视觉实例。
- 验证：Unity 完成 `NetworkCharacterSync.cs` 重新导入与 `Assembly-CSharp` 编译，编译输出无错误。
- 计数：`0/5 → 1/5`。

## 2026-10-11：运动快照拆分与异常丢弃日志

- 快照类型拆分：新增 `Core.Scripts.Character.Animation.CharacterMotionSnapshot`，含三个可传输字段，作为网络传输的唯一格式；`NetworkCharacterMovementSync` 的 `OnDeserialize` 构造快照，`PlayerCharacterController.ReceiveRemoteMotion` 接收快照。线上格式为 1 字节状态 + 2 个 `float` 方向分量 + 1 个 `float` 权重，字节布局未变。
- 类型分离使网络能提供的字段与表现层需要的字段在类型上区分，`CharacterMotion` 增加本地专有字段时远程角色不会取到默认值。
- 异常丢弃日志：越界快照按失败项区分原因输出 `Debug.LogWarning`，状态编号超上限、方向长度越界、权重越界分别可辨，并按 1 秒间隔限流。
- 验证：Unity Console 0 错误 0 警告；`Core.EditorTests` 27 个测试全部通过。
- 文档与计数：`Sync_Protocol.md` 的字段说明与校验说明已同步。Multiplayer 维护计数 `4/5 → 5/5`。

## 2026-10-10：清理运动同步残留记录

- `NetworkCharacterSync.cs` 中 `OnCharacterMovementStateChanged` 的半截 `SyncVar` 注释残骸已删除，序列化字段与同步行为未变；`characterId` 的 `SyncVar` 与 `CommandSetCharacter` 链路未动。
- `NetworkPlayer.prefab` 上的残留运动同步组件记录已删除，`NetworkCharacterSync` 为根节点最后一个组件。
- 验证：`Assets/Core` 缺失脚本 GUID 归零。维护计数保持 `4/5`。

## 2026-10-10：清理残留组件记录并撤回错误表述

- `Networking_Guide.md` 兼容性规则一节记录 Prefab 残留记录已清理，根节点为 6 个组件、末尾 `NetworkCharacterSync`。
- 维护计数保持 `1/5`。

## 2026-10-08：角色控制器身份查询改为一次性缓存

- 控制器缓存自身网络身份组件及缺失结果；身份在首次初始化前配置，本地/远程归属属性实时读取。网络子模型和 Animator 的延迟装配不受影响。
- 测试覆盖缺失缓存、已有身份和 Animator 后挂载；PlayMode 网络任务成功，完成 12 项、未报告失败，EditMode 8/8；控制台无错误或警告。
- 维护计数 `3/5 -> 4/5`。

## 2026-10-08：单机相机路径取消全局查找

- `SetStandaloneCameraEnabled` 为实例方法，直接切换配置的 Camera、ThirdPersonCamera、AudioListener；场景扫描与父级网络身份检查已移除。动态网络表现的装配缓存逻辑不变。
- EditMode 场景与连接配置测试 8/8；PlayMode 网络与相机测试任务成功，完成 49 项、未报告失败。
- 计数 `2/5 -> 3/5`。

## 2026-10-08：单机角色切换移除全局查找

- `ApplyPresentationMode`、`SetStandalonePlayerEnabled` 为实例方法，通过 `standalonePlayer` 场景序列化引用调用 `SetActive`，角色全局查找和父级身份查询已移除。
- 绑定场景引用并重新加载场景后，EditMode 7/7、网络表现 PlayMode 9/9 通过。
- 计数 `1/5 -> 2/5`。

## 2026-09-30：连接状态与单机入口分流修复

- 联机表现以 `NetworkClient.isConnected=true` 为启用条件。
- 已连接后禁用 PersistentScene 的场景单机角色，消除两个网络玩家之外的第三个角色。
- 未连接和重试阶段保留单机角色、输入、相机及物理更新。

## 2026-09-30：双编辑器联机与后加载相机修复

- 通过重建后的 `Server_12_7` 专用服务器验证两个 Unity 编辑器同时连接，KCP 7777 握手和玩家生成均成功。
- 修正本地角色 Prefab 根引用和出生点高度，网络角色不再从地形下方生成。
- `NetworkCharacterManager` 增加 `SceneManager.sceneLoaded` 处理，解决 Additive 玩法场景的非网络相机在联机状态下仍启用的问题。

## 2026-09-29：建立 Mirror 网络模块权威入口

- 依据 `Assets/Core/Scripts/Networking/` 和 PersistentScene 建立模块文档。
- 网络实现由 Mirror 组件直接同步承载，玩家同步方向为 `ClientToServer`。

## 2026-09-29：建立协议模块权威入口

- 依据当前 Mirror 组件和玩家 Prefab 建立协议边界文档。
- 协议由 Mirror 内置消息和 NetworkTransform 序列化承载，没有项目自定义协议源码。

## 2026-09-29：建立专用服务器模块权威入口

- 依据 PersistentScene、Mirror NetworkManager、KCP 配置和 Server_7_0 构建建立模块文档。
- Server 模块由 Mirror Headless 配置承载，没有独立服务器源码目录。
