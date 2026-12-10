# Mirror 常用 API

本页按用途整理 Mirror 的常用接口，同时标出当前工程已经接入的调用点。Mirror 源码位于 `Assets/Plugins/Mirror/`，版本 96.11.2，依据 `Assets/Plugins/Mirror/version.txt`。网络运行时、同步边界与构建配置分别见 `Y_MultipleAgentWorkflow/Multiplayer/Multiplayer_Guide.md`、`Y_MultipleAgentWorkflow/Multiplayer/Sync_Protocol.md` 和 `Y_MultipleAgentWorkflow/Project/Mirror_KCP_Config.md`。

表格的位置写成 `文件:行`。Mirror 文件以 `Assets/Plugins/Mirror/` 为根，工程文件位于 `Assets/Core/Scripts/`。

## 目录

- [当前工程已使用的接口](#当前工程已使用的接口)
- [连接与运行态](#连接与运行态)
- [玩家生成与出生点](#玩家生成与出生点)
- [身份与所有权](#身份与所有权)
- [状态同步](#状态同步)
- [消息](#消息)
- [生命周期回调](#生命周期回调)
- [网络组件](#网络组件)
- [常用接口清单](#常用接口清单)
- [启动与停止](#启动与停止)
- [连接与玩家](#连接与玩家)
- [网络对象](#网络对象)
- [同步集合与字段](#同步集合与字段)
- [消息与序列化](#消息与序列化)
- [变换与动画](#变换与动画)
- [场景](#场景)
- [时间与诊断](#时间与诊断)
- [选择原则](#选择原则)
- [相关文档](#相关文档)

## 当前工程已使用的接口

### 连接与运行态

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkManager.singleton` | 取唯一的网络管理器 | `AutoStartClient.cs:53` |
| `NetworkManager.StartClient` | 客户端发起连接 | `AutoStartClient.cs:70` |
| `NetworkManager.networkAddress` | 客户端连接地址 | `AutoStartClient.cs:73` |
| `NetworkManager.transport`、`KcpTransport.Port` | 读取传输层与端口 | `AutoStartClient.cs:81`、`NetworkManager.cs:65` |
| `NetworkServer.active`、`NetworkClient.active` | 判断网络侧是否在运行 | `AutoStartClient.cs:31`、`PlayerCharacterController.cs:174` |
| `NetworkClient.isConnected` | 判断客户端已建立连接 | `AudioPlayerManager.cs:122`、`AudioTriggerManager.cs:53`、`AttackSync.cs:23`、`PlayerCharacterController.cs:186`、`NetworkCharacterManager.cs:285` |
| `NetworkClient.ready` | 判断客户端完成 Ready | `NetworkAudioPlayer.cs:15`、`AttackSync.cs:44` |
| `NetworkClient.localPlayer` | 取本机玩家对象 | `AudioPlayerManager.cs:121`、`AudioTriggerManager.cs:57`、`AttackSync.cs:29`、`InventoryManager.cs:185`、`NetworkCharacterManager.cs:211` |

### 玩家生成与出生点

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkManager` 子类 | 扩展玩家生成流程 | `NetworkSpawnManager.cs:16` |
| `OnServerAddPlayer` | 服务器为连接生成玩家 | `NetworkSpawnManager.cs:52` |
| `GetStartPosition`、`startPositions` | 选择空闲出生点 | `NetworkSpawnManager.cs:26`、`NetworkSpawnManager.cs:29` |
| `NetworkServer.AddPlayerForConnection` | 绑定玩家对象与连接 | `NetworkSpawnManager.cs:72` |
| `OnServerDisconnect`、`OnStopServer` | 断线与停止时清理记录 | `NetworkSpawnManager.cs:91`、`NetworkSpawnManager.cs:103` |

### 身份与所有权

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkBehaviour` | 网络行为基类 | `CharacterIdSync.cs:21`、`CharacterMotionSync.cs:15`、`NetworkAudioPlayer.cs:9`、`DestructionSync.cs:9` |
| `NetworkIdentity` | 网络对象身份组件 | `PlayerCharacterController.cs:127`、`PlayerSpawnPointReceiver.cs:39`、`AttackSync.cs:19`、`Loot.cs:120` |
| `isLocalPlayer` | 判断当前对象是否为本机玩家 | `CharacterIdSync.cs:35`、`NetworkAudioPlayer.cs:15`、`AttackSync.cs:24`、`PlayerSpawnPointReceiver.cs:45`、`Loot.cs:121`、`PlayerCharacterController.cs:191` |
| `isOwned` | 判断当前对象是否由本机拥有 | `CharacterMotionSync.cs:50`、`CharacterMotionSync.cs:95` |

### 状态同步

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `[SyncVar]` | 同步角色编号 | `CharacterIdSync.cs:24` |
| SyncVar hook | 编号变化后刷新表现 | `CharacterIdSync.cs:143` |
| `SyncDirection.ClientToServer` | 拥有者上行、服务器转发 | `CharacterMotionSync.cs:31` |
| `SyncMethod.Reliable` | 使用可靠通道 | `CharacterMotionSync.cs:34` |
| `SyncMode.Observers` | 发送给观察者 | `CharacterMotionSync.cs:37` |
| `syncInterval` | 两次同步的间隔 | `CharacterMotionSync.cs:41` |
| `SetDirty` | 标记组件待同步 | `CharacterMotionSync.cs:51` |
| `OnSerialize`、`OnDeserialize` | 手写快照序列化 | `CharacterMotionSync.cs:62`、`CharacterMotionSync.cs:84` |
| `NetworkWriter`、`NetworkReader` | 写入与读取快照字段 | `CharacterMotionSync.cs:71`、`CharacterMotionSync.cs:90` |

### 消息

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `[Command]` | 客户端上行请求 | `CharacterIdSync.cs:123`、`NetworkAudioPlayer.cs:26`、`DestructionSync.cs:31` |
| `[ClientRpc(includeOwner = false)]` | 服务器广播给其他观察者 | `NetworkAudioPlayer.cs:33`、`DestructionSync.cs:20` |

### 生命周期回调

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `OnStartServer` | 服务器侧生成时初始化 | `CharacterIdSync.cs:47` |
| `OnStartClient` | 客户端侧生成时装配 | `CharacterIdSync.cs:56` |
| `OnStartLocalPlayer` | 本机玩家启动时上报 | `CharacterIdSync.cs:65` |
| `OnStopClient` | 客户端对象销毁时清理 | `CharacterIdSync.cs:92` |

### 网络组件

| 组件 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkTransformReliable` | 玩家网络根的位姿同步 | `Multiplayer_Guide.md:34`、`Multiplayer_Guide.md:104` |
| `NetworkStartPosition` | 玩法场景中的出生点 | `Multiplayer_Guide.md:36` |
| `NetworkManagerHUD` | 运行时连接界面 | `Multiplayer_Guide.md:35` |

## 常用接口清单

### 启动与停止

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkManager.StartServer` | 启动服务器 | `NetworkManager.cs:333` |
| `NetworkManager.StartClient` | 启动客户端 | `NetworkManager.cs:403` |
| `NetworkManager.StartHost` | 同时启动服务器与本地客户端 | `NetworkManager.cs:457` |
| `NetworkManager.StopServer` | 停止服务器 | `NetworkManager.cs:589` |
| `NetworkManager.StopClient` | 停止客户端 | `NetworkManager.cs:631` |
| `NetworkManager.StopHost` | 停止宿主 | `NetworkManager.cs:581` |
| `NetworkManager.isNetworkActive` | 任一侧运行中 | `NetworkManager.cs:157` |
| `NetworkManager.maxConnections` | 最大连接数 | `NetworkManager.cs:75` |

### 连接与玩家

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkServer.connections` | 服务器全部连接 | `NetworkServer.cs:72` |
| `NetworkServer.spawned` | 服务器已生成对象 | `NetworkServer.cs:81` |
| `NetworkClient.spawned` | 客户端观察到的已生成对象 | `NetworkClient.cs:62` |
| `NetworkManager.numPlayers` | 有玩家对象的连接数 | `NetworkManager.cs:154` |
| `NetworkServer.AddPlayerForConnection` | 给连接生成玩家 | `NetworkServer.cs:1241` |
| `NetworkServer.ReplacePlayerForConnection` | 替换连接的玩家对象 | `NetworkServer.cs:1291` |
| `NetworkServer.SetClientReady` | 服务器标记客户端 Ready | `NetworkServer.cs:1416` |
| `NetworkClient.Ready` | 客户端发送 Ready | `NetworkClient.cs:1063` |
| `NetworkConnection.identity` | 连接绑定的玩家对象 | `NetworkConnection.cs:29` |
| `NetworkConnection.isReady` | 连接是否完成 Ready | `NetworkConnection.cs:23` |
| `NetworkConnectionToClient.observing` | 连接当前观察到的对象集合 | `NetworkConnectionToClient.cs:26` |

### 网络对象

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkServer.Spawn` | 生成已登记 Prefab 的网络对象 | `NetworkServer.cs:1704` |
| `NetworkServer.Spawn` 带 assetId 与 owner | 指定资产编号与拥有者 | `NetworkServer.cs:1711` |
| `NetworkServer.UnSpawn` | 移出网络世界并保留对象 | `NetworkServer.cs:1902` |
| `NetworkServer.Destroy` | 销毁网络对象并通知客户端 | `NetworkServer.cs:1909` |
| `NetworkIdentity.netId` | 网络对象标识 | `NetworkIdentity.cs:131` |
| `NetworkIdentity.assetId` | 对象对应的 Prefab 资产编号 | `NetworkIdentity.cs:155` |
| `NetworkIdentity.connectionToClient` | 服务器侧的拥有者连接 | `NetworkIdentity.cs:201` |
| `NetworkIdentity.connectionToServer` | 客户端侧到服务器的连接 | `NetworkIdentity.cs:198` |
| `isServer`、`isClient` | 对象所在的网络侧 | `NetworkIdentity.cs:89`、`NetworkIdentity.cs:74` |
| `isServerOnly`、`isClientOnly` | 对象只存在于一侧 | `NetworkIdentity.cs:109`、`NetworkIdentity.cs:112` |

### 同步集合与字段

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `[SyncVar]` | 同步字段 | `Attributes.cs:15` |
| `SyncList<T>` | 同步列表 | `SyncList.cs:7` |
| `SyncList<T>.OnChange` | 列表变化回调 | `SyncList.cs:40` |
| `SyncList<T>.Operation` | 变化类型 | `SyncList.cs:24` |
| `SyncDictionary<TKey, TValue>` | 同步字典 | `SyncDictionary.cs:421` |
| `SyncSet<T>` | 同步集合 | `SyncSet.cs:7` |
| `SyncDirection` | 同步方向 | `NetworkBehaviour.cs:37` |
| `SyncMethod` | 可靠或不可靠 | `NetworkBehaviour.cs:33` |
| `SyncMode` | 同步的观察者范围 | `NetworkBehaviour.cs:42` |
| `syncInterval` | 同步间隔 | `NetworkBehaviour.cs:54` |
| `SetDirty` | 标记待同步 | `NetworkBehaviour.cs:244` |
| `OnSerialize`、`OnDeserialize` | 自定义序列化 | `NetworkBehaviour.cs:1225`、`NetworkBehaviour.cs:1232` |

### 消息与序列化

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `[Command]` | 客户端调用、服务器执行 | `Attributes.cs:25` |
| `[ClientRpc]` | 服务器调用、客户端执行 | `Attributes.cs:35` |
| `[TargetRpc]` | 服务器调用、指定客户端执行 | `Attributes.cs:45` |
| `[Server]`、`[Client]` | 限制方法执行侧 | `Attributes.cs:55`、`Attributes.cs:69` |
| `[ServerCallback]`、`[ClientCallback]` | 限制 Unity 回调执行侧 | `Attributes.cs:62`、`Attributes.cs:76` |
| `[Scene]` | 场景路径字段选择器 | `Attributes.cs:81` |
| `NetworkMessage` | 自定义消息接口 | `NetworkMessage.cs:3` |
| `NetworkClient.RegisterHandler<T>` | 客户端注册消息处理 | `NetworkClient.cs:564` |
| `NetworkServer.RegisterHandler<T>` | 服务器注册消息处理 | `NetworkServer.cs:1090` |
| `NetworkClient.Send<T>` | 客户端发送消息 | `NetworkClient.cs:507` |
| `NetworkConnection.Send<T>` | 连接发送消息 | `NetworkConnection.cs:86` |

### 变换与动画

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkTransformReliable` | 可靠位姿同步组件 | `Components/NetworkTransform/NetworkTransformReliable.cs:9` |
| `ServerTeleport` | 服务器传送并清理旧插值 | `Components/NetworkTransform/NetworkTransformBase.cs:373` |
| `NetworkAnimator` | 同步 Animator 参数与触发 | `Components/NetworkAnimator.cs:20` |

### 场景

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkManager.onlineScene`、`offlineScene` | 联机场景与离线场景 | `NetworkManager.cs:104`、`NetworkManager.cs:98` |
| `NetworkManager.ServerChangeScene` | 服务器切换场景并通知客户端 | `NetworkManager.cs:815` |
| `NetworkManager.RegisterStartPosition` | 注册出生点 | `NetworkManager.cs:1106` |
| `NetworkManager.GetStartPosition` | 按策略取出生点 | `NetworkManager.cs:1128` |
| `NetworkManager.playerSpawnMethod` | 出生点选择策略 | `NetworkManager.cs:125` |
| `NetworkManager.startPositions` | 已注册的出生点 | `NetworkManager.cs:132` |

### 时间与诊断

| 接口 | 用途 | 位置 |
| --- | --- | --- |
| `NetworkTime.time` | 服务器时间 | `NetworkTime.cs:74` |
| `NetworkTime.localTime` | 本地网络时间 | `NetworkTime.cs:35` |
| `NetworkTime.rtt` | 往返时延 | `NetworkTime.cs:140` |
| `NetworkManagerHUD` | 运行时连接界面 | `NetworkManagerHUD.cs:10` |
| `NetworkStatistics` | 网络统计显示 | `Components/NetworkStatistics.cs:15` |
| `NetworkPingDisplay` | 延迟显示 | `Components/NetworkPingDisplay.cs:12` |
| `NetworkDiscovery` | 局域网发现 | `Components/Discovery/NetworkDiscovery.cs:13` |
| `KcpTransport.Port` | KCP 监听端口 | `Transports/KCP/KcpTransport.cs:21` |

## 选择原则

本地输入、相机和表现走普通 C# 方法，跨端请求才进入 Mirror。

持续状态使用 `SyncVar` 与同步集合，一次性事件使用 RPC。`SyncVar` 保存同步后的当前值，不保证逐次播放中间变化。

`[Command]` 放在拥有者的玩家对象上，服务器重新校验距离、资格与请求内容。网络对象的创建与销毁走 `NetworkServer.Spawn` 与 `NetworkServer.Destroy`。

客户端没有服务器连接表。玩家数在服务器侧由 `NetworkManager.numPlayers` 得出，等价于 `NetworkServer.connections` 中 `identity` 非空的连接数；客户端只能数 `NetworkClient.spawned` 中带玩家组件的对象。

## 相关文档

- 网络运行时与组件职责：`Y_MultipleAgentWorkflow/Multiplayer/Multiplayer_Guide.md`
- 同步字段与消息边界：`Y_MultipleAgentWorkflow/Multiplayer/Sync_Protocol.md`
- KCP 参数、玩家 Prefab 与构建：`Y_MultipleAgentWorkflow/Project/Mirror_KCP_Config.md`
- 按需求选择 API 的教程：`docs/Plans/MVP编码教程/Mirror网络API总览.md`
