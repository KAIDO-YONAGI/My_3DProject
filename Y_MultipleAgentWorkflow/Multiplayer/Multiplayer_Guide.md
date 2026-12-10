# Mirror 网络运行时

文档 ID：`MULTIPLAYER-GUIDE`
状态：`Active`
最后核验：`2026-12-01`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

### 维护触发

修改 `Assets/Core/Scripts/Networking/`、Mirror 组件列表、同步方向、连接策略、玩家生成、角色装配、相机归属、网络音频或破坏事件流程时更新本文档。

## 文档内目录

- [当前组件](#当前组件)
- [连接与玩家生成](#连接与玩家生成)
- [角色装配](#角色装配)
- [表现模式与相机收拢](#表现模式与相机收拢)
- [同步边界](#同步边界)
- [源码字段说明](#源码字段说明)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

## 当前组件

- `AutoStartClient`：编辑器和普通客户端读取 `NetworkManager.networkAddress` 发起连接，断线后按重试间隔重连。批处理进程、活动 Server 和活动 Client 跳过自动连接。
- `NetworkCharacterManager`：按角色编号维护一份完整角色 Prefab，装配网络玩家表现，按身份管理相机、输入、控制器和碰撞体，并切换单机与联机表现。
- `EnemyFootTracker`：挂在 `NetworkPlayer` 根节点下的 `NetworkGamePlayModule` 上，网络身份与角色碰撞体从玩家根解析；本地玩家位于远程角色下方且目标脚底处于相机视口内时显示红色三角形。箭头尖端以角色碰撞体底部为锚点，朝向本地相机，保持屏幕尺寸，并通过专用材质穿过平台显示。角色高度与视口条件由各客户端本地计算。
- `CharacterIdSync`：同步 `characterId`，通过 `CommandSetCharacter` 接收本地玩家启动时上报的本机默认编号和本地拥有者提交的角色选择。
- `CharacterMotionSync`：同步运动表现快照（状态编号、局部方向、动画权重），拥有者上行、服务器校验并转发、远程客户端据此驱动动画。线格式与约束见 `Sync_Protocol.md` 的「运动表现」一节。
- `NetworkAudioPlayer`：接收 `AudioPlayerManager` 转交的本地音效请求，仅由本地拥有者通过 Command 上行音效类型和可选位置，服务器经 ClientRpc 转发给观察者，拥有者由 `includeOwner = false` 排除。
- `DestructionSync`：接收本地攻击经 `AttackSync` 提交的 `CommandAttack`，请求携带攻击类型、真实命中点、命中方块位置键、伤害、世界水平半径与平台 ID；服务器通过 `RpcRequestAttack` 通知其他观察者按平台 ID 与位置键结算，远端结算有效时发布 `DestructionEventSO` 表现通知。
- `NetworkPlayer.prefab`：根节点承载 `Transform`、`NetworkIdentity`、`NetworkTransformReliable`、`CharacterController`、`PlayerCharacterController`、`CharacterIdSync`、`CharacterMotionSync` 与 `PlayerSpawnPointReceiver`；根节点下嵌套 `Assets/Core/Prefabs/Characters/NetworkGamePlayModule.prefab`，承载 `NetworkAudioPlayer`、`DestructionSync` 与 `EnemyFootTracker`，脚底箭头 `EnemyFootArrow` 是该模块的子对象；`Attack` 所在的 `LocalGamePlayModule.prefab` 由组装链路只为本地拥有者装配。
- `PersistentScene` 的 `Managers/NetworkManager` 节点：承载 Mirror `NetworkManager`、`NetworkManagerHUD`、`KcpTransport` 和 `AutoStartClient`。
- `NetworkStartPosition`：玩法场景 `MultiplayerSampleScene` 中的两个网络出生点。

项目网络脚本位于 `Assets/Core/Scripts/Networking/`：`Connection/` 放自动连接，`Sync/` 放角色编号、运动、音频与破坏请求同步，`CharacterPresentation/` 放角色表现装配。

`FeedbackEventSO` 是跨模块的音效请求入口，载荷为 `AudioRequest`，包含音效类型和可选世界坐标。`AudioPlayerManager` 统一订阅该事件并负责本地播放；联网且存在本地玩家时，再把请求交给该玩家网络根下 `NetworkGamePlayModule` 上的 `NetworkAudioPlayer`。网络组件只校验本地拥有者与客户端 Ready 状态，随后通过 Command 和 ClientRpc 向其他观察者转发。

`Attack` 在组件内持有一份 `AttackSync`。桥接器缓存玩家根的 `NetworkIdentity`，按 `NetworkClient.localPlayer` 缓存玩家层级内的 `DestructionSync`，在已连接、组件属于本地玩家且客户端 Ready 时提交 `CommandAttack`。本地射线破坏结算成功后，`Attack` 直接提交 `AttackRequestPack`，并在本地攻击回路末尾将同一个载荷发布到 `DestructionEventSO`。`PlatformLocalPosition` 是射线真实命中点的平台局部坐标，`PlatformLocalBlockKey` 是命中方块的位置键（整数），`Radius` 为世界单位的水平半径。服务器通过 `RpcRequestAttack(includeOwner = false)` 让远端观察者按平台 ID 与位置键重建世界破坏中心并结算，随后发布同一载荷供表现订阅者使用；拥有者不接收 RPC，因此本地表现只触发一次。

## 连接与玩家生成

```text
AutoStartClient.StartClient
  → NetworkClient.Connect
  → KcpTransport.ClientConnect
  → KcpClient 使用 UDP 与服务器握手
  → NetworkClient.Ready
  → NetworkClient.AddPlayer
  → NetworkManager.OnServerAddPlayer
  → NetworkServer.AddPlayerForConnection
  → 各客户端收到 NetworkPlayer 的 Spawn 数据
  → 本地玩家启动，上报本机默认角色编号
```

`NetworkManager.onlineScene` 为空。Mirror 完成认证后直接发送 Ready 和 AddPlayer。服务器以 `Random` 模式从两个 `NetworkStartPosition` 中选取位置，实例化 `NetworkPlayer` 并绑定到连接。

## 角色装配

`NetworkPlayer` 是统一的网络根，具体角色模型在每个客户端本地装配。

1. 服务器在 `CharacterIdSync.OnStartServer` 写入服务器配置的默认 `characterId`，作为客户端未上报时的兜底编号随初始 Spawn 下发。
2. 客户端在 `OnStartLocalPlayer` 把本机 `NetworkCharacterManager.defaultCharacterId` 通过 `CommandSetCharacter` 上报一次，服务器校验通过后覆盖 `characterId`。
3. 客户端在 `OnStartClient` 和 `OnStartLocalPlayer` 应用角色编号。
4. `NetworkCharacterManager` 根据 `CharacterIdSync.characterId` 从 `characters` 数组取得完整角色 Prefab。
5. 单机直接使用完整 Prefab；联机本地和远程实例化同一份 Prefab。
6. 视觉实例成为网络根子对象，局部位置和旋转归零。
7. 联机实例上的 `PlayerCharacterController` 与 `CharacterController` 停用，网络根负责输入、运动和碰撞。
8. 网络根的 `PlayerCharacterController` 绑定视觉实例的 Animator 和动画配置。
9. 本地 Camera、`ThirdPersonCamera` 和 `AudioListener` 启用并绑定为 `inputSpace`；远程对应组件保持关闭。
10. 组装链路停用视觉 Prefab 内只服务单机的 `LocalGamePlayModule` 副本，并只为本地拥有者实例化玩家根上的 `LocalGamePlayModule`、绑定玩家根与本地输入相机；远程角色不装配。

装配边界为：Mirror 把远程视觉角色挂在带 `NetworkTransformReliable` 的 `NetworkPlayer` 根节点下，视觉子预制件只提供模型、动画配置和相机，网络同步组件只放在根节点；网络请求组件与脚底示踪组件位于根节点下的 `NetworkGamePlayModule` 子对象，网络身份由根节点提供；`Attack` 所在的 `LocalGamePlayModule` 只为本地拥有者装配，远程角色不装配。角色根控制器位于 `Character/`，运动算法位于 `Character/Movement/`，五态代码位于 `Character/Movement/States/`。

角色条目使用下标表达角色编号，每个下标保存一份完整角色 Prefab。默认编号取客户端本机 `NetworkCharacterManager.defaultCharacterId`，由本地玩家启动时上报；服务器自身的配置值是客户端未上报或上报编号无效时的兜底。角色资源对照见 `../Project/Project_Guide.md`。

每个网络玩家在 `presentations` 字典中对应一条 `CharacterPresentationState`，保存视觉实例、角色编号、来源 Prefab、已配置的本地身份以及相机组件数组。实例有效、编号和来源 Prefab 相同时复用该状态；身份相同时直接返回，身份变化时使用缓存组件重新配置相机和输入参考空间。编号或来源 Prefab 变化时替换实例，已销毁的实例重新装配。

装配时读取视觉 Prefab 的显式 `CharacterVisual` 引用，停用不属于当前用途的 Camera、`AudioListener` 和 `ThirdPersonCamera`，再配置本地相机目标；视觉的 Animator 与输入相机通过 `BindModel` 交给网络根控制器。角色视觉 Prefab 是 `CharacterRig` 的 Variant，相机与控制器组件随 Variant 继承。角色组件不通过运行时层级扫描补齐模型配置。

网络根的 `PlayerCharacterController` 在 `Awake` 解析自身 `NetworkIdentity` 并创建运动对象，专用服务器不创建。本地与远程归属在回调时读取，不缓存布尔标志。

视觉绑定由装配流程显式调用 `BindModel`：动画驱动随首次绑定创建，同一实例的身份变化只更新输入参考。模型替换先 `UnbindModel` 再绑定新实例，运动驱动在替换过程中沿用同一实例，解绑后动画引用为空。

## 表现模式与相机收拢

单机角色通过管理器的场景序列化引用切换激活状态，单机相机、控制器和监听器由对应的场景引用数组启停。`ApplyPresentationMode`、`SetStandalonePlayerEnabled`、`SetStandaloneCameraEnabled` 均为实例方法，新增场景组件必须显式配置。动态生成的网络表现仍在装配时缓存自身子层级组件。

`NetworkCharacterManager` 在 `NetworkClient.isConnected=true` 后进入联机表现模式：

- 收起场景单机角色。
- 保留所有 Mirror 创建的网络根。
- 每个网络根只保留一个当前角色表现。
- 仅本地拥有者启用 Camera、`ThirdPersonCamera` 和 `AudioListener`。
- Additive 场景加载完成后再次应用相同规则。

两名客户端连接同一服务器时，每端显示两个网络角色，其中一个是本地拥有者，一个是远程同步角色。

## 同步边界

- `NetworkTransformReliable.SyncDirection=ClientToServer`。
- 本地拥有者移动网络根，变换数据发送到服务器。
- 服务器缓冲并广播变换快照。
- 远程客户端插值应用位置和旋转。
- `CharacterIdSync.characterId` 是 `SyncVar`。
- `CommandSetCharacter` 将本地角色选择提交到服务器，服务器校验后更新 `SyncVar`。Host 和远端客户端使用同一入口，表现刷新交给 SyncVar hook。

客户端和服务器使用相同的 NetworkBehaviour 顺序、组件布局和序列化字段。消息分层、字段约束和兼容规则见 `Sync_Protocol.md`。

代码状态机在本地生成 `Idle`、`Run`、`Sprint`、`Rising`、`Falling`。远程控制器不读取输入，不运行 `CharacterMotor.Tick`，当前位置由变换快照驱动，动画由收到的运动快照驱动，首个快照到达前使用 Idle。运动状态的传输格式见 `Sync_Protocol.md` 的「运动表现」一节。

## 源码字段说明

`Assets/Core/Scripts/Networking/` 中的可配置字段通过中文 `Tooltip` 提供用途、单位和配置约束。运行时缓存与关键装配入口使用源码注释说明数据归属和调用关系。

- `AutoStartClient`：两个自动连接开关分别用于编辑器和构建客户端；服务端地址统一配置在 `NetworkManager.networkAddress`；重连间隔使用真实时间秒。连接端口配置在 `KcpTransport.Port`。
- `NetworkCharacterManager`：`characters` 按下标保存每个角色的一份完整 Prefab；`defaultCharacterId` 是本机默认编号，客户端在本地玩家启动时上报它，服务器进程内的该字段是兜底编号。`presentations` 统一维护每个玩家的装配状态，清理时解除动画和输入引用、停用并销毁实例、移除该状态。
- `CharacterIdSync`：`characterId` 由服务器写入并经 `SyncVar` 同步；`playerController` 缓存网络根上的运动控制器。本机默认编号在本地玩家启动时上报一次，运行中的角色选择由拥有者经同一个 `Command` 提交到服务器，服务器拒收未通过校验的编号并记录警告。
- `CharacterMotionSync`：按 `syncInterval` 以可靠 `ClientToServer` 向观察者同步运动快照；越界快照丢弃并限流记录警告。上行读取根控制器缓存的当前快照。

