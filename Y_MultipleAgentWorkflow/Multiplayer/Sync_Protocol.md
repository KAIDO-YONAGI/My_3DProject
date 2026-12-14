# 同步协议

文档 ID：`SYNC-PROTOCOL`
状态：`Active`
最后核验：`2026-12-01`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

### 维护触发

修改传输参数、Mirror 消息流程、Command、SyncVar、NetworkTransform、网络音频或破坏事件、序列化字段或兼容规则时更新本文档。

## 文档内目录

- [协议分层](#协议分层)
- [传输层](#传输层)
- [Mirror 消息层](#mirror-消息层)
- [现有同步字段](#现有同步字段)
  - [角色变换](#角色变换)
  - [角色编号](#角色编号)
  - [运动表现](#运动表现)
  - [音频事件](#音频事件)
  - [破坏事件](#破坏事件)
- [兼容性规则](#兼容性规则)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

## 协议分层

```text
UDP Datagram
  → kcp2k 通道头与连接 Cookie
  → KCP 可靠传输或非可靠直传
  → Mirror Transport 事件
  → Mirror 连接、Ready、AddPlayer、Spawn 和状态消息
  → NetworkTransformReliable 变换数据
  → CharacterIdSync 角色编号
  → CharacterMotionSync 运动快照
  → NetworkAudioPlayer 音频事件
  → DestructionSync 投掷发射与命中事件
```

## 传输层

- 服务器监听 UDP `7777`。
- KCP 可靠通道负责握手、确认、重传、窗口和分片。
- 非可靠通道保留 kcp2k 通道头与 Cookie，数据直接交给上层。
- KCP 客户端和服务器在 EarlyUpdate 接收数据，在 LateUpdate 刷新发送。

## Mirror 消息层

- 连接建立后，Mirror 完成认证并进入 Ready。
- `AddPlayerMessage` 请求服务器创建当前连接的玩家对象。
- Spawn 数据携带 `NetworkIdentity`、初始 Transform 和 NetworkBehaviour 初始状态。
- Entity State 数据携带 NetworkBehaviour 的增量状态。

## 现有同步字段

### 角色变换

`NetworkTransformReliable` 使用 `ClientToServer` 方向。本地拥有者序列化位置和旋转，服务器接收后广播，远程客户端通过快照缓冲插值显示。

### 角色编号

`CharacterIdSync.characterId` 是 `SyncVar`。服务器持有最终值，客户端 Hook 收到变化后重新装配角色表现。

本地玩家启动上报本机默认编号，运行中由本地拥有者调用 `SetLocalCharacter` 提交角色选择，两者共用同一个上行入口：

```text
OnStartLocalPlayer 上报本机默认编号 / SetLocalCharacter 提交角色选择
  → CommandSetCharacter
  → 服务器校验角色编号
  → 更新 characterId
  → SyncVar Hook
  → 各客户端重新装配对应表现
```

Host 和远端客户端通过同一个 `CommandSetCharacter` 入口提交角色选择。服务器在 `OnStartServer` 写入的默认编号是客户端未上报时的兜底值，收到上报后按角色 Prefab 列表校验，拒收未通过校验的编号并记录警告。表现由 SyncVar hook 驱动，客户端装配状态按实例、编号、来源 Prefab 和本地身份判断复用与刷新。

### 运动表现

运动状态、局部方向和动画权重经拥有者客户端上行，服务器校验后转发给其他观察者。线格式如下：

| 字段 | 线格式 | 约束 |
|---|---|---|
| 运动状态 | `byte` | `Idle=0`、`Run=1`、`Sprint=2`、`Rising=3`、`Falling=4` |
| 局部运动方向 | `Vector2`，两个 `float` | 有限数值，向量长度在单位圆容差内 |
| 动画权重 | `float` | 有限数值，位于 `[0,1]` |

- 采用可靠 `ClientToServer` 自定义序列化，组件挂在 `NetworkPlayer` 根节点；传输 `CharacterMotionSnapshot` 的三个原始字段，即 `CharacterMotion` 中能够跨客户端复现的那部分，`IsGrounded`、`WantsSprint` 等派生属性与 Animator 对象、全部动画参数、物理速度均不上线。
- 拥有者每帧标记待发送，实际发送频率由 Mirror 与 `syncInterval` 控制，静止时持续发送。服务器校验后将组件标记为待转发，最近一份有效快照随下一次发送广播给其他观察者。
- 离散状态按快照时间切换，同状态内的方向与权重插值。
- 接收端校验枚举、有限数值和范围；异常快照丢弃并保持最后有效状态，丢弃按 1 秒间隔限流输出警告并按失败项区分原因（状态编号超上限多属双端版本不一致）。服务端只做校验和转发，位置保持客户端权威。
- 本地拥有者只运行本地状态机，不应用回传快照；回传快照的三个字段仍完整读取后丢弃，保证 `OnDeserialize` 读取字节数与 `OnSerialize` 写入一致，初始 Spawn 同样适用；Host 上的远程角色同样按收到的快照驱动。
- 根控制器提供只读当前快照属性和远程快照接收入口。延迟装配和换角色保留根运动快照，首个快照到达前使用 Idle。

验收覆盖首次加入、延迟装配、换角色、停止移动与异常快照，以及同版本双客户端、Host、专用服务器与延迟条件下的位置和状态时序。

### 音频事件

其他模块通过 `FeedbackEventSO.RequestAudio` 发布 `AudioRequest`，载荷包含 `AudioType` 和可选 `WorldPosition`。命中消息驱动的音效（`BarrelExplosion` 与 `RockBroken`）由各端就地播放；拾取音效 `PickUp` 属于客户端本地反馈。三者都不进入 `NetworkAudioPlayer`。普通音效请求由 `AudioPlayerManager` 本地播放后交给本地 `NetworkAudioPlayer`：

```text
本地输入
  → FeedbackEventSO
  → AudioPlayerManager 本地播放
  → 本地玩家 NetworkAudioPlayer
  → Command
  → 服务器
  → ClientRpc(includeOwner = false)
  → 其他观察者按可选 WorldPosition 播放
```

`AudioPlayerManager` 是音频事件的唯一订阅者，网络组件不持有事件资产或订阅生命周期。`NetworkAudioPlayer` 只允许本地拥有者在客户端 Ready 后发送 Command；远端 ClientRpc 保持拥有者排除，避免本地即时播放重复。无世界坐标的请求远端仍按 2D 音效播放。

起跳、跑步与受伤请求由本地玩家的 `CharacterAudioEmitter` 发布，沿用上述转发链路；跑步片段由各客户端按 `AudioConfig` 的顺序模式循环选取。拾取成功由 `InventoryManager` 按掉落物位置请求 `PickUp`，只在本机播放。

### 破坏事件

`StatsManager` 在道具使用时更新 `AttackRangeMultiplier`。普通攻击的半径在射线结算时计算，油桶的半径在投出时固定。两者都将含倍率的世界水平半径写入 `AttackRequestPack.Radius`。

`DestructionSync` 位于 `NetworkPlayer` 的 `NetworkGamePlayModule`。`AttackSync` 使用本地玩家身份在客户端 Ready 时提交命令。两个消息共用 Mirror 默认可靠有序通道，服务器转发的 ClientRpc 均排除拥有者。

| 消息 | 路径 | 载荷 |
|---|---|---|
| `ProjectileLaunchPack` | `CommandLaunch` → `RpcLaunch` | `Id`、`AttackType`、`Origin`、`Velocity`、`Gravity`、`RollSpeed`、`Lifetime`、`LaunchTime` |
| `AttackRequestPack` | `CommandAttack` → `RpcRequestAttack` | `AttackType`、`ProjectileId`、`WorldHitPoint`、`HasPlatform`、`PlatformId`、`PlatformLocalPosition`、`PlatformLocalBlockKey`、`Radius`、`Damage` |

`Explosion` 表示普通准心攻击，平台命中时直接结算。`BarrelExplosion` 表示油桶。投掷端在发射时同步轨迹，首次实体接触时同步命中。观察端用网络时间与 `LaunchTime` 的差值计算位置和横滚，禁用本地碰撞。双方飞行超时均直接回收。

```text
投出 → CommandLaunch → 服务器 → RpcLaunch → 观察端创建飞行实例
命中 → 本地结算并发布 DestructionEventSO
     → CommandAttack → 服务器 → RpcRequestAttack
     → 观察端按玩家身份和编号去重、结束飞行、按需复算平台
     → DestructionEventSO → 各端音效池与粒子池
```

每个 `DestructionSync` 以本玩家的 `Id` 和 `ProjectileId` 关联两类消息，记录最近 256 个油桶命中编号。`HasPlatform` 为真时按平台登记 ID、局部整数方块键和世界半径复算破坏。普通攻击在复算有效时发布表现。油桶命中独立使用 `WorldHitPoint` 播放一次爆炸，包括方块消失、飞行实例已回收和非平台实体接触的情况。

## 兼容性规则

客户端与服务器使用相同的玩家 Prefab 组件布局、NetworkBehaviour 顺序、同步字段和序列化配置。网络组件或同步字段发生变化时，同时构建并部署客户端与服务器。

`NetworkPlayer.prefab` 的根节点组件顺序为 `Transform`、`NetworkIdentity`、`NetworkTransformReliable`、`CharacterController`、`PlayerCharacterController`、`CharacterIdSync`、`CharacterMotionSync`、`PlayerSpawnPointReceiver`；`NetworkAudioPlayer` 与 `DestructionSync` 位于根节点下的 `NetworkGamePlayModule` 子对象，`EnemyFootTracker` 与箭头子对象 `EnemyFootArrow` 同在该子对象内。追加网络行为组件时保持原 NetworkBehaviour 顺序，网络行为追加到 `NetworkGamePlayModule` 的组件末尾。

