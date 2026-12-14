# Project 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-12-14：音效素材规范化与背景音乐接入

- `Tools/AudioTools/normalize_sfx.py` 统一处理 `Assets/Materials/SFX/` 的素材：mp3 重新编码，`Explosion.wav` 与 `岩石碎裂.wav` 移到 SFX 根目录，`.meta` 随文件移动。
- `AudioType` 精简为 `None`、`Jump`、`Run`、`Hurt`、`PickUp`、`RockBroken`、`BarrelExplosion` 与 `LoadScene`，`AudioConfig.asset` 的 `type` 与条目同步。
- 音量：`AudioItem` 增加 `volume`；`AudioConfigSO` 提供 `GetSFXItem`、`GetBGMItem` 与 `GetBGMItemVolume`；背景音乐实际音量为 `bgmVolume` 乘当前片段局部音量，播放中修改在 `Update` 同步。
- 空间音效：`AudioPlayer` 创建音源时读取 `sfxRolloffMode`、`sfxMinDistance`、`sfxMaxDistance`；常驻场景取 `Linear`、3 米与 60 米。
- 音效池：上限 48、预热 12，满容量时按播放顺序链表回收最早的声音。
- 背景音乐素材位于 `Assets/Materials/SFX/BGM/`，`MonkeysSpinningMonkeys.ogg` 为 Kevin MacLeod 的 CC BY 4.0 曲目，来源与处理见 `BGM_CREDITS.md`。
- 维护计数：`3/5 → 4/5`。

## 2026-12-14：SO 脚本按功能域分目录

- `Assets/Core/Scripts/SO/` 的 17 个脚本按功能域移入 `Common/`、`Scene/`、`Item/`、`Player/`、`UI/`、`Effects/`、`Platform/`，命名空间同步改为 `Core.Scripts.SO.<功能域>`。依据：`Assets/Core/Scripts/SO/Item/ItemSO.cs:4`、`Assets/Core/Scripts/SO/Platform/DestructionEventSO.cs:5`。
- 38 个引用文件的 `using` 按实际用到的类型改为分域导入，例如 `Assets/Core/Scripts/Gameplay/Inventory/InventoryManager.cs:6` 至 `:8`。`Assets/Tests/` 的反射类型名同步改为完整路径，例如 `Assets/Tests/PlayMode/Camera/RangeLootBehaviourTests.cs:130` 的 `SO.Item.ItemSO`、`Assets/Tests/PlayMode/Camera/AttackServiceBehaviourTests.cs:34` 的 `Core.Scripts.SO.Player.PlayerStatsSO`。
- 脚本 `.meta` 随文件移动，GUID 与 `HEAD` 一致；Unity 刷新记录为 `moved=17`，`Assets/Core/SO/` 下的资产引用未变。
- 验证：`dotnet build Assembly-CSharp-Editor.csproj` 退出码 `0`，0 错误；反射字符串与 23 个声明类型逐个比对，全部命中。
- 维护计数：保持 `3/5`。本条只调整目录与命名空间，行为不变。

## 2026-12-14：共用动画 Controller 落地过渡中断配置

- `Assets/Materials/Models/Resources/CharacterLocomotion.controller` 的落地返回转换允许目标状态中断，落地过渡期间再次起跳不等待过渡播完；反向过渡与过渡时长不变。依据：`Assets/Materials/Models/Resources/CharacterLocomotion.controller:1385`。
- 两份角色 Prefab 的根 Animator 更新模式改为 Normal，动画在 Update 阶段采样，与 Update 中的运动和接地信号同帧。依据：`Assets/Core/Prefabs/Characters/娜娜莉（学园之星）.prefab:18679`、`Assets/Core/Prefabs/Characters/娜娜莉（华丽飞踢）.prefab:17660`。
- 验证：`git diff --check` 退出码 `0`；与 `HEAD` 逐行比较，控制器与两份 Prefab 各仅对应字段 1 行差异。独立验收结果见 `Character/DeveloperLog.md` 的「落地过渡允许起跳中断」。
- 维护计数：`2/5 → 3/5`。

## 2026-12-14：音频顺序播放与攻击破坏音效

- `AudioConfigSO` 增加 `SFXPlaybackMode` 与带顺序序号的 `GetSFXClip`：`Sequential` 按 `items` 顺序循环，`Random` 保持权重随机；`AudioPlayerManager` 按音效类型维护顺序游标。依据：`Assets/Core/Scripts/Audio/AudioEnums.cs:26`、`Assets/Core/Scripts/Audio/AudioConfigSO.cs:48`、`Assets/Core/Scripts/Audio/AudioPlayerManager.cs:180`。
- `AudioConfig.asset` 的 `Run` 条目改为顺序模式。依据：`Assets/Core/SO/Audio/AudioConfig.asset:78`。
- `AudioTriggerManager` 订阅命中通知并按攻击类型映射音效：`AttackType.Explosion → AudioType.RockBroken`，`AttackType.BarrelExplosion → AudioType.BarrelExplosion`。两类音效在 `AudioPlayerManager` 中跳过网络转发，由各端命中表现就地播放。依据：`Assets/Core/Scripts/Audio/AudioTriggerManager.cs:39`、`:51`、`Assets/Core/Scripts/Audio/AudioPlayerManager.cs:132`、`:139`。
- `InventoryManager` 在拾取请求至少放入一个物品后，按掉落物世界位置请求 `AudioType.PickUp`；`PickUp` 与命中音效同样只在本机播放。常驻场景已为该组件接上 `FeedbackEventSO`。依据：`Assets/Core/Scripts/Gameplay/Inventory/InventoryManager.cs:167`、`:175`、`Assets/Core/Scenes/PersistentScene.unity:3874`。
- `Assets/Tests/PlayMode/Camera/RangeLootBehaviourTests.cs` 与 `AttackServiceBehaviourTests.cs` 在装配 `InventoryManager` 时补上 `feedbackEvent` 注入。
- 验证：csc 按 `Assembly-CSharp`、`Core.EditorTests` 与 `Core.Camera.PlayModeTests` 的 rsp 编译到临时目录，退出码均为 `0`；Unity 2022.3.62f3 重新编译通过，`Editor.log` 无 `error CS`。未在 Test Runner 执行测试。
- 维护计数：`1/5 → 2/5`。

## 2026-12-14：快捷栏道具与爆炸表现

- `Assets/Core/Scripts/Gameplay/Inventory/InventoryManager.cs` 按配置入栏和使用，`Assets/Core/Editor/RangeLoot/RangeLootAssetBuilder.cs` 管理范围道具和图标。`ParticlePlayerManager` 与 `AudioPlayerManager` 独立回收爆炸表现。
- Unity EditMode 任务 `ceb593442a3e44c8a6385b643e34fcd3` 通过 21 项，覆盖 20 个范围预制体、详情、轨迹与音频。PlayMode 用例 `ParticlePoolReusesInstancesAfterSceneCleanup` 覆盖粒子扩容与回收。
- 维护计数：`0/5 → 1/5`。

## 2026-12-14：岩石碎裂音效导入与登记

- 音效位于 `Assets/Materials/SFX/岩石碎裂/岩石碎裂.wav`，为 48 kHz 单声道 16 位 PCM。素材选用 OpenGameArt 的 `bfh1_rock_breaking_01.ogg`，来自 rubberduck 的 [75 CC0 breaking / falling / hit sfx](https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx)，许可为 CC0 1.0。
- `AudioType` 在 `Run` 之后新增 `RockBroken`，`AudioConfig.asset` 按 `type: 15` 登记该片段。依据：`Assets/Core/Scripts/Audio/AudioEnums.cs:21`、`Assets/Core/SO/Audio/AudioConfig.asset:78`。
- 导入设置与 `Explosion.wav` 一致：PCM、关闭预加载、启用 normalize。
- 维护计数保持 `0/5`。本条对应素材导入与配置登记，音频链路机制未变。

## 2026-12-14：爆炸特效与音效资产

- `Tools/Explosion/Explosion.blend` 内嵌爆炸源图集，Unity 图集和材质位于 `Assets/Materials/Particles/Explosion/`，空间音效位于 `Assets/Materials/SFX/Explosion/`。
- `Assets/Core/Prefabs/GamePlay/Effects/Explosion.prefab` 配置一次性粒子、空间音效和销毁行为。素材来源、许可和导入流程见 `Project_Guide.md` 的「爆炸特效与音效导入」。
- Unity 2022.3.62f3 导入图集为 4096 × 4096，音效为 44.1 kHz 单声道。预览场景在三个时间点渲染出不同帧，粒子模拟结束时数量归零，音频片段有有效 PCM 信号。
- 维护计数保持 `0/5`。本条对应独立表现资产与文档。

## 2026-12-11：角色骨架抽取与 Prefab 目录分组

- `Assets/Core/Prefabs/` 按用途分为 `Characters/`、`GamePlay/`、`System/`、`Voxel/`：网络玩家 Prefab 位于 `Assets/Core/Prefabs/System/NetworkPlayer.prefab`，网络与本地玩法模块位于 `Characters/`，物品栏与范围拾取物位于 `GamePlay/Inventory/`。
- 新增 `Assets/Core/Prefabs/Characters/CharacterRig.prefab`，两份角色 Prefab 改为它的 Variant，共用相机、控制器与出生点接收组件。依据：`Assets/Core/Prefabs/Characters/CharacterRig.prefab:10`、`Assets/Core/Prefabs/Characters/娜娜莉（学园之星）.prefab:18656`。
- 文档同步：`Project_Guide.md`、`Project_Overview.md`、`Router.md`、`Project/Router.md`、`Mirror_KCP_Config.md` 的 Prefab 路径按当前目录更新。
- 验证：`CharacterRig` 与两份角色 Prefab 的本地 fileID 引用全部可解析、锚点无重复；Unity 2022.3.62f3 重新导入无报错。
- 维护计数：`1/5 → 2/5`。

## 2026-12-10：网络玩家根节点组件治理

- `NetworkPlayer.prefab` 根节点保持 8 个组件，`EnemyFootTracker` 与箭头子对象 `EnemyFootArrow` 移入内嵌的 `NetworkGamePlayModule.prefab`。依据：`Assets/Core/Prefabs/NetworkPlayer.prefab:10`、`Assets/Core/Prefabs/NetworkGamePlayModule.prefab:89`。
- 文档同步：`Project_Guide.md` 的 NetworkPlayer Prefab 组件说明与范围拾取物小节的脚底箭头归属。
- 验证：两个 Prefab 内部锚点无重复、本地 fileID 引用全部可解析；Unity 2022.3.62f3 重新导入无报错。
- 维护计数：`0/5 → 1/5`。

## 2026-12-10：范围倍率掉落物与 Blender 模型

- `Tools/RangeLoot/build_range_loot.py` 在 Blender 中生成乘算、加算立体字和红色三角形，源文件为 `Tools/RangeLoot/RangeLoot.blend`，模型清单为 `Tools/RangeLoot/models.json`，Unity 预览为 `Tools/RangeLoot/preview.png`。
- `LootBase` 统一触发器、本地身份、生成锁定与回收，`Loot` 和 `AttackRangeLoot` 继承该基类。依据：`Assets/Core/Scripts/Gameplay/Inventory/LootBase.cs:7`、`AttackRangeLoot.cs:13`。
- `RangeLootAssetBuilder` 装配 `Assets/Core/Prefabs/Inventory/AttackRange/` 的 20 个 Prefab、`NetworkPlayer` 脚底箭头与 `VoxelArena` 的 4 个拾取物样本。依据：`Assets/Core/Editor/RangeLoot/RangeLootAssetBuilder.cs:21`。
- 验证记录为 `Tools/RangeLoot/validation.json`：编辑模式专项 15 项通过，运行模式专项 12 项通过；模型正面与厚度由 Unity 预览确认。
- 扩展平台回归 39 项失败，包含旧烘焙类型与网格测试接口引用不匹配，证据为 `Assets/Tests/Editor/PlatformOptimization/VoxelPlatformRendererTests.cs:1445`、`:1579` 与 `Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformBaking.cs:7`。
- 维护计数：`4/5 → 0/5`。资产目录、掉落物职责、Blender 制作入口、准心半径和网络玩家 Prefab 说明按当前实现复核。

## 2026-12-10：开局条件进入 ArenaStartTrigger

- `VoxelPlatformDestructionTrigger` 改名为 `ArenaStartTrigger`，仍是 `YSingleton`（`Assets/Core/Scripts/VoxelPlatform/Destruction/ArenaStartTrigger.cs:16`）。
- 开局条件：进入触发器的玩家数达到 `NetworkManager.singleton.numPlayers` 时广播开局事件，随后放开平台刚体、开启围栏并结算区域破坏（`ArenaStartTrigger.cs:57`、`:61`、`:68`）；玩家离开时递减计数，下限为零（`:73`）。
- 区域结算由 `SetInitPlatform` 执行，`oneShot` 只约束区域破坏（`ArenaStartTrigger.cs:81`）。
- 文档同步：`Project_Guide.md` 的开局入口说明、`docs/VoxelPlatformRenderer.md` 与 `docs/体素平台结构.md` 的触发器条目、`docs/images/` 两张结构图的类名按当前实现改写。
- 维护计数：`3/5 → 4/5`。

## 2026-12-10：体素平台方块数据按表拆分

- 运行时拆表：`VoxelPlatformBlock` 只保留位置键、分块键、遮挡资格、启停与几何；`occupied` 的值改为 `VoxelPlatformBlockOccupancy`（分块键 + 启停），渲染配置按材质存入 `renderSettings`，碎块来源按方块位置存入 `fragments`，源引用按方块位置存入 `sources`。占据索引命中后按记录的分块回到该分块的方块列表取运行记录。依据：`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformData.cs:9`、`:39`、`:46`、`:54`、`:67`，`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformBlockTable.cs:14-20`、`:52`、`:86-118`。
- 消费方：几何判定与分块刷新读取占据记录；网格构建与碰撞构建按材质读取渲染配置；碎块池改为接收调用方传入的碎块来源；运行状态按位置查询源引用与碎块来源。依据：`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformGeometry.cs:85-101`，`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs:149-165`、`:315-317`，`Assets/Core/Scripts/VoxelPlatform/Collision/VoxelPlatformCollisionBuilder.cs:119-121`，`Assets/Core/Scripts/VoxelPlatform/Fragments/VoxelPlatformFragments.cs:40-45`、`:197-200`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:127`、`:236-240`，`Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs:52-115`、`:177-195`。
- 烘焙拆表：`VoxelPlatformBakedBlock` 只存落格、启停与几何；新增 `bakedFragments` 与 `bakedRenderSettings` 两个序列化列表，按方块位置与材质各存一份；烘焙导出与加载在方块表附属表之间转换。依据：`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformData.cs:78`、`:106`、`:115`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs:23-24`，`Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformBaking.cs:38-52`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:58-92`，`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformBlockTable.cs:136-168`。
- 资产迁移：`Platform_Circle_R25.prefab` 的 1,976 条与 `VoxelArena.unity` 的 11,776 条记录拆成方块、碎块来源、材质配置三部分，逐条对照迁移前的值一致；1,976 + 11,776 条碎块来源按位置保存，1 + 6 个平台共 28 条材质配置，同材质配置冲突 0。`bakedChunks` 内容保持不变。依据：`Assets/Core/Prefabs/MinecraftClassic/Platform_Circle_R25.prefab:10217`、`Assets/Core/Scenes/VoxelArena.unity:52947`。
- 测试同步：碎块 Prefab 断言改读 `bakedFragments`；无平台组件的运行状态构造补两个烘焙列表参数。依据：`Assets/Tests/Editor/PlatformOptimization/VoxelPlatformRendererTests.cs:462-469`、`:826-835`。
- 验证：MSBuild 编译 `Assembly-CSharp.csproj` 与 `Core.EditorTests.csproj` 均为 0 错误；编辑器内 Unity 编译与资产导入由已打开实例完成，未运行 EditMode 与 PlayMode。
- 文档与计数：`docs/VoxelPlatformRenderer.md` 的数据组织、索引表与碎块示例、`docs/体素平台结构.md` 的 `VoxelPlatformData` 职责同步。Project 维护计数 `2/5 → 3/5`。

## 2026-12-10：体素平台方块记录按职责拆分

- 数据结构：`VoxelPlatformBlock` 原 20 个平铺字段拆为落格与运行状态 4 项、几何组 `VoxelPlatformBlockGeometry`、碎块来源组 `VoxelPlatformFragmentSpec`、渲染配置组 `VoxelPlatformRenderSettings`，以及可空的源引用 `VoxelPlatformSourceBinding`；`VoxelPlatformBakedBlock` 由 16 个平铺字段改为同样的三组加 4 项直字段，`ToBaked` 与 `ToRuntimeBlock` 由逐字段抄写改为分组整体赋值。源引用只在编辑布局采集时创建，烘焙记录不保存。依据：`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformData.cs:9`、`:19-25`、`:27-40`、`:43-51`、`:53-60`、`:62-73`、`:75-84`、`:86-107`。
- 消费方：字段路径改写覆盖方块表、几何判定、网格构建、碰撞构建、碎块池、破坏筛选、运行状态与源同步；源引用读取改为先取 `Source` 再取组件。依据：`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformBlockTable.cs:32`、`:93-94`，`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformGeometry.cs:46-49`、`:92`、`:103-114`，`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs:103-120`、`:150-165`，`Assets/Core/Scripts/VoxelPlatform/Collision/VoxelPlatformCollisionBuilder.cs:89-95`、`:119`，`Assets/Core/Scripts/VoxelPlatform/Fragments/VoxelPlatformFragments.cs:43-48`、`:76`、`:197-200`，`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTargeting.cs:195-232`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:92-96`、`:135-137`、`:200-203`，`Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs:67-114`、`:177-197`、`:214-229`。
- 烘焙数据：`Platform_Circle_R25.prefab` 的 1,976 条与 `VoxelArena.unity` 的 11,776 条方块记录从平铺键就地改为嵌套分组，与 `git show HEAD` 的逐条值对照一致。依据：`Assets/Core/Prefabs/MinecraftClassic/Platform_Circle_R25.prefab:10217`、`Assets/Core/Scenes/VoxelArena.unity:52947`。
- 测试同步：`NestedPrefabBakeReferencesPureFragmentPrefabWithoutIntact` 按分组取碎块来源字段；烘焙类型顶层字段仍不含组件引用，`BakedBlockDataDoesNotRetainSourceComponents` 保持成立。依据：`Assets/Tests/Editor/PlatformOptimization/VoxelPlatformRendererTests.cs:462-469`、`:235-242`。
- 验证：MSBuild 编译 `Assembly-CSharp.csproj` 与 `Core.EditorTests.csproj` 均为 0 错误，剩余警告为既有的 MSB3277 引用冲突与 `AutoStartClient.autoConnectInPlayer` 未使用字段；工程由已打开的编辑器实例占用，未运行 EditMode 与 PlayMode。
- 文档与计数：`docs/VoxelPlatformRenderer.md` 的数据组织与碎块示例、`docs/体素平台结构.md` 的 `VoxelPlatformData` 职责同步。Project 维护计数 `1/5 → 2/5`。

## 2026-12-09：事件改为 SO 接线与 lambda 具名化

- 事件迁移：`InventoryManager.InventoryChanged` 与 `PlayerStatsModel`、`IPlayerStatsReadOnly` 的 `HealthChanged`、`StatsChanged` 改为 SO 事件资产。新增 `HealthChangedEvent.asset`、`StatsChangedEvent.asset`、`InventoryChangedEvent.asset`，类型为 `VoidEventSO`，放在 `Assets/Core/SO/Events/`，共删除 5 处 `event` 声明与 7 处 `Invoke` 调用。`StatsManager` 在生命上限、当前生命、复活、伤害、速度五个写入口广播，`InventoryManager` 在入包与移除两处广播；`HealthView` 把资产传给 `HealthController` 订阅，`InventoryCanvasView` 直接订阅同一资产；`PersistentScene` 为四个组件接线。依据：`Assets/Core/Scripts/Character/Stats/StatsManager.cs:17`、`:20`、`:46`、`:61`、`:68`、`:75`，`Assets/Core/Scripts/Inventory/InventoryManager.cs:39`、`:90`、`:162`，`Assets/Core/Scripts/Character/Stats/HealthController.cs:21`，`Assets/Core/Scripts/Inventory/InventoryCanvasView.cs:42`，`Assets/Core/Scripts/Character/Stats/HealthView.cs:31`。
- lambda 具名化：生产代码 6 处、测试 30 处。`VoxelPlatformSourceSync` 的轮询回调改为 `VisitBlockDuringPoll` 加两个字段，`VoxelPlatformDestructionTargeting` 的索引重建改为 `IndexBlock` 加一个字段，两者继续使用 `ForEachBlock`；`SceneChanger` 用每次加载新建的 `AdditiveLoadCapture` 接收 `sceneLoaded`，两个加载协程重叠时不再共用字段；`NetworkSpawnManager` 的 `RemoveAll` 改传静态方法；`VoxelPlatformRendererBaker` 的 `SelectMany` 与 `Where` 改为循环。测试的 LINQ 谓词、`Assert.Throws`/`DoesNotThrow` 回调与 `Application.LogCallback` 改为私有方法，捕获值放入测试类字段。依据：`Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs:150`、`:164`，`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTargeting.cs:42`、`:48`，`Assets/Core/Scripts/Scene/SceneChanger.cs:59`、`:284`，`Assets/Core/Scripts/Networking/Connection/NetworkSpawnManager.cs:29`、`:46`，`Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs:47`、`:126`。
- 验证：Unity 2022.3.62f3 的 `DotNetSdkRoslyn/csc.dll` 编译 `Assembly-CSharp`、`Assembly-CSharp-Editor`、`Core.EditorTests`、`Core.Camera.PlayModeTests`、`Core.Scene.PlayModeTests`、`Core.Networking.PlayModeTests`，退出码均为 `0`，只保留既有 `AutoStartClient.autoConnectInPlayer` 警告；工程由已打开的编辑器实例占用，未运行 EditMode 与 PlayMode。
- 文档同步：`Character_Guide.md` 的数值事件描述、`Project_Guide.md` 的物品栏事件资产、`RULES.md` 新增事件接线与 lambda 两条约定。维护计数 `0/5 → 1/5`。

## 2026-12-09：体素平台烘焙链路收编到 Baking/Editor

- 烘焙链路整体移入编辑器程序集：`VoxelPlatformBaking` 从 `Baking/` 迁到 `Baking/Editor/`，入口改为 `VoxelPlatformBaking.Bake(renderer, sourceObjects)`，回写组件节点引用由 `VoxelPlatformRenderer.CaptureResourceRoots` 完成；新增 `VoxelPlatformBakeObjectPool` 承接上一轮烘焙子对象的复用与销毁；`Assets/Editor/VoxelPlatformRendererBaker.cs` 迁到同一目录，菜单、资产写入与源层级剥离继续由它承担。文件与 `.meta` 一并迁移。依据：`Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformBaking.cs:14`、`:20`、`:35`、`:85`，`Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs:125`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs:108`。
- 运行程序集删除烘焙成员：`VoxelPlatformRenderer.Bake` 与 `BakeWithSources`、`VoxelPlatformMeshBuilder` 与 `VoxelPlatformCollisionBuilder` 的 `BeginBake`/`EndBake` 及烘焙复用池、`VoxelPlatformRuntime.CollectBakedBlocks`。构建器改为可替换的对象来源属性 `SurfaceObjectSource`、`CollisionObjectSource`，烘焙在编辑器中注入复用池；方块记录导出改由 `VoxelPlatformRuntime.Blocks` 读取。运行程序集只剩方块与分块记录、源同步和烘焙结果加载。依据：`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs:41`，`Assets/Core/Scripts/VoxelPlatform/Collision/VoxelPlatformCollisionBuilder.cs:34`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:29`。
- 组件身份不变：`VoxelPlatformRenderer` 与 `VoxelPlatformBakeExclusion` 留在运行程序集，命名空间、类名与 `.meta` GUID 不变，场景与 Prefab 无需重挂组件。核对结果：`VoxelArena` 的 6 个平台组件与 1 个排除标记、`Platform_Circle_R25.prefab` 的平台组件全部解析，缺失脚本为 0。
- 测试同步：`VoxelPlatformRendererTests` 新增 `BakePlatform()`，12 处烘焙调用改走编辑器程序集入口。依据：`Assets/Tests/Editor/PlatformOptimization/VoxelPlatformRendererTests.cs:1380`。
- 验证：Unity MCP `refresh_unity` 强制刷新后编译无错误，`read_console` 无 error 条目；编辑器内端到端烘焙两个相邻方块得到 2 个网格、2 条方块记录、1 个分块，加载烘焙结果后合并表面为 20 个三角形，重烤复用同一表面子对象，`StripSourceHierarchy` 后 `Intact` 归零；`BakePrefab` 在临时 Prefab 上生成运行用资源与 `_Authoring` 副本，剥离后 `Intact` 为 0，临时资产随后删除。EditMode `VoxelPlatformRendererTests` 运行 64 项、35 通过、29 失败，失败项均为 `Triangles()` 读取组件上不存在的 `RenderedTriangleCount` 造成的空引用；该统计属性在未提交改动中已从组件移除，不属于本次范围。
- 文档同步：`Project_Guide.md` 的平台子目录职责与烘焙入口、`Project_Overview.md` 的模块树、`Router.md` 的证据路径。维护计数 `4/5 → 5/5`，复核后重置为 `0/5`。

## 2026-12-09：平台破坏链路清理不可达与重复守卫

- `VoxelPlatformDestruction`：注册入口删除场景有效性校验，唯一发布端 `VoxelPlatformRegister` 在发布前已判定同一场景有效且已加载；`DestroyAt` 删除半径的有限性判断与 0 下限夹取，半径由 `CollectAroundWorldCenter` 统一规范化；`FindRegisteredPlatform` 删除重复 Platform Id 的结算拒绝分支，注册入口已拒绝同 ID 异平台并对同一平台就地更新，注册表内不会出现同 ID 两条。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:65`、`:77`、`:86`、`:122`、`:124`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRegister.cs:74`、`:81`。
- `VoxelPlatformDestructionTargeting`：删除出队列列与圆的相交复判，邻居列入队前已用同一函数判定，起始列包含圆心必然相交；半径的 NaN/Infinity 校验与 0 下限夹取保留在这一处，覆盖本地攻击与网络载荷两条链路。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTargeting.cs:53`、`:61`、`:65`、`:73`。
- `VoxelPlatformRuntime`：命中反查删除 CollisionRoot 归属校验，`TryGetChunk` 只命中碰撞构建器登记并挂在根节点下的碰撞体；`DestroyBlocks` 删除非活动方块跳过，三个调用方在收集阶段已按活动状态过滤且结果不重复。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:111`、`:113`、`:199`，`Assets/Core/Scripts/VoxelPlatform/Collision/VoxelPlatformCollisionBuilder.cs:115`。
- `VoxelPlatformDestructionTrigger`：删除 `regions` 判空与空区域提前返回，Unity 序列化不产生 null 数组，收到 `OnTriggerEnter` 说明层级内有碰撞体，`DestroyInRegions` 已有空集合返回。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTrigger.cs:46`、`:69`，`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:169`。
- `Attack`：命中判定由平台 ID 单条表达，破坏失败时结果中的平台 ID 为零。依据：`Assets/Core/Scripts/Character/Interactions/Attack.cs:101`，`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:155`。
- 验证：`dotnet build Assembly-CSharp.csproj -t:Rebuild` 与 `dotnet build Core.EditorTests.csproj -t:Rebuild` 均为 0 错误，只保留既有警告；Unity EditMode 与 PlayMode 未运行，工程由已打开的编辑器实例占用。
- 文档同步：`Project_Guide.md` 的注册与查询缓冲描述、`docs/VoxelPlatformRenderer.md` 的射线缓冲、批量结算与配置读取描述。维护计数 `3/5 → 4/5`。

## 2026-12-09：收窄破坏射线查询与平台运行状态的创建时机

- `DestroyFromRay` 只保留命中筛选。入口删除射线参数的有限性、方向零长度、检测距离与半径校验，删除负半径钳制与方向归一化，删除 `ignoredRoot` 判空；这些输入来自 `DestroyFromAim` 的 Transform 与 `[Min]` 序列化字段，唯一生产调用链不产生非法值。`DestroyAt` 仍按网络载荷校验参数与平台 ID。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:120`、`:132`、`:152`，`Assets/Core/Scripts/Character/Interactions/Attack.cs:126`。
- 射线缓冲容量机制删除：`initialRayHitCapacity`、`maxRayHitCapacity`、可复用缓冲与扩容重查、缓冲填满后改走 `Physics.RaycastAll` 的分支一并移除，查询由单次 `Physics.RaycastAll` 完成；`PersistentScene` 上对应的两个序列化值同步删除。依据：`VoxelPlatformDestruction.cs:157`，`Assets/Core/Scenes/PersistentScene.unity:1366`。
- `VoxelPlatformRenderer` 的运行状态与资源对象改为 `Awake` 单点创建，`SurfaceRoot`、`CollisionRoot`、`FragmentRoot` 直接读取序列化字段，`CaptureResourceRoots` 从 `runtime.Resources` 回写三个字段，`OnDisable` 直接清理运行状态。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs:27`、`:30`、`:41`、`:73`、`:128`。
- 测试同步：射线容量用例改为不依赖容量的 `RayDestructionSkipsDenseNonPlatformHits`；`DestructionInspectorParametersSurviveEditorSerialization` 删除两条容量断言；`FragmentRootSurvivesRuntimeRecreationWithoutDuplication` 以重新执行 `Awake` 覆盖重建复用；`DestroyFromRay` 辅助方法增加四参重载，用破坏服务节点占位忽略根节点。依据：`Assets/Tests/Editor/PlatformOptimization/VoxelPlatformRendererTests.cs:1150`、`:1048`、`:899`、`:1425`。
- 验证：`dotnet build Assembly-CSharp.csproj -t:Rebuild` 与 `dotnet build Core.EditorTests.csproj -t:Rebuild` 均为 0 错误。文档同步 `Project_Guide.md`、`Scene_Guide.md`、`Router.md` 与 `Architecture/Composition/Composition_Guide.md`。维护计数 `2/5 → 3/5`。

## 2026-12-01：Project 域文档与体素平台注释同步复核

- 体素平台结构按当前实现校正：`VoxelPlatformRenderer` 实现 `ISerializationCallbackReceiver`，序列化前把资源对象当前的表面、碰撞与碎块根节点回写到序列化字段；`VoxelPlatformResources` 持有平台根节点与三个生成节点，按需创建缺少的节点，并按播放状态释放运行时对象，不持有平台组件。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs:13`、`:16`、`:126`、`:136`，`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformResources.cs:8`、`:23`、`:54`。
- 运行状态与协作对象的依赖关系按实现校正：`VoxelPlatformRuntime` 接收资源对象、`BakedBlocks` 与 `BakedChunks`，`UseBakedSurface`、`Rebuild` 与破坏结算经 `Resources.PlatformRoot`、`Resources.CollisionRoot` 取平台节点；烘焙入口为 `VoxelPlatformBaking.Bake(runtime, sourceObjects)`，编辑器入口调用 `renderer.BakeWithSources(successfulSources)`。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:28`、`:35`、`:123`，`Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformBaking.cs:13`，`Assets/Editor/VoxelPlatformRendererBaker.cs:125`。
- 协作类的显式依赖：`VoxelPlatformMeshBuilder`、`VoxelPlatformCollisionBuilder` 与 `VoxelPlatformFragments` 的构造函数接收 `VoxelPlatformResources`，`VoxelPlatformSourceSync` 与 `VoxelPlatformDestructionTargeting` 接收平台根 `Transform`；`VoxelPlatformGeometry` 不带构造参数，只静态调用 `VoxelPlatformResources.Release`。依据：`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs:43`、`Assets/Core/Scripts/VoxelPlatform/Collision/VoxelPlatformCollisionBuilder.cs:44`、`Assets/Core/Scripts/VoxelPlatform/Fragments/VoxelPlatformFragments.cs:34`、`Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs:38`、`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTargeting.cs:26`、`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformGeometry.cs:141`。
- 注释复核：范围内已无「平台组件创建或持有根节点、组件负责 `Release`」的表述，`Release` 调用点全部为 `VoxelPlatformResources.Release`；同批更正三处角色命名，`VoxelPlatformRenderer` 的「破坏服务」改为「破坏结算组件」、「保存资源对象当前持有的平台根节点引用」改为「保存资源对象当前持有的表面、碰撞与碎块根节点引用」，`VoxelPlatformDestruction` 的「场景服务」改为「场景中的平台注册组件」。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs:26`、`:135`，`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:326`。
- 测试断言按实现核对：`RuntimeRebuildsDestroysAndClearsWithoutPlatformComponent` 以 `VoxelPlatformResources` 与 `VoxelPlatformRuntime` 组合替代平台组件，`FragmentRootSurvivesRuntimeRecreationWithoutDuplication` 覆盖根节点回写与重建复用，烘焙后断言 `surfaceRoot`、`collisionRoot` 序列化引用。依据：`Assets/Tests/Editor/PlatformOptimization/VoxelPlatformRendererTests.cs:820`、`:899`、`:1268`。
- 文档同步：`Project_Guide.md` 的角色脚本目录、测试程序集、圆形平台结构、显式依赖与烘焙入口、`NetworkManager` 配置载体、`NetworkPlayer` 根节点组件数与 `Attack`、`ThirdPersonCamera` 归属按实现更正；三渲二着色器与编辑器工具的位置改为 `Assets/Plugins/Toon/`，xLua 运行库与编辑器脚本改为 `Assets/Plugins/XLua/`，角色模型与共用 Controller 改为 `Assets/Materials/Models/`，顶层资产目录表按实际目录重写。`Mirror_KCP_Config.md` 的 Transport 与 KCP 参数配置位置改为 `PersistentScene` 的 `NetworkManager` 对象，构建场景清单补 `VoxelArena`；`Router.md` 的任务路由、证据路径与并发资源同步。依据：`Assets/Core/Scripts/Character/PlayerCharacterController.cs:7`、`Assets/Tests/PlayMode/Scene/Core.Scene.PlayModeTests.asmdef`、`Assets/Core/Prefabs/NetworkPlayer.prefab`、`Assets/Core/Scenes/PersistentScene.unity`、`ProjectSettings/EditorBuildSettings.asset`、`Assets/Plugins/Toon/`、`Assets/Plugins/XLua/`、`Assets/Materials/Models/`。
- 本轮为纯文档与注释维护，`Project/Router.md` 维护计数保持 `2/5`，不增加业务计数；未执行编译与测试。

## 2026-11-30：体素平台收编调优参数与破坏服务

- `VoxelPlatformSettings` 收编为 `VoxelPlatformManager.Settings` 嵌套结构，默认取值保留在管理器的字段初始值与结构的 `Default` 上，独立脚本与 `.meta` 删除。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformManager.cs:9`、`:42`、`:83`。
- `PlatformDestructionService` 并入 `VoxelPlatformDestruction`：注册表、射线缓冲与区域查询缓冲由常驻组件持有，三个纯转发入口成为实体方法，重复的 XML 文档删除；`RegisterPlatform` 与 `UnregisterScene` 成为组件的私有事件处理器。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:54`、`:126`、`:171`、`:191`、`:213`、`:264`。
- `VoxelPlatformRenderer.RefreshChangedBlocks` 纯转发删除，`LateUpdate` 直接调用运行时状态的同名方法。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs:62`。
- `VoxelPlatformChunkUpdates` 并入 `VoxelPlatformMeshBuilder.cs`，类型与命名空间不变。依据：`Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs:319`。
- 同批修正：`VoxelPlatformDestructionVolume.WorldBounds` 合并重复的 `<summary>`；`VoxelPlatformDestructionTrigger.Fire()` 去掉未被使用的返回值；`VoxelPlatformBakeExclusion` 命名空间由 `Baking` 改为 `Authoring`，两个调用文件的冗余 `using` 删除。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionVolume.cs:53`、`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTrigger.cs:74`、`Assets/Core/Scripts/VoxelPlatform/Authoring/VoxelPlatformBakeExclusion.cs:3`。
- 脚本数量与体积：体素平台脚本 22 → 19 个 `.cs`，行数合计 2771；公开破坏入口 `DestroyFromAim`、`DestroyAt`、`DestroyFromRay`、`DestroyInRegions` 与 `SetBlockActive`、`Rebuild`、`UseBakedSurface` 保持不变，序列化字段与资产布局未改，不需要重烤平台。
- 测试同步：`VoxelPlatformRendererTests` 的 5 处 `RefreshChangedBlocks` 调用改走运行时状态，1 处 `service` 字段反射改为组件上的 `UnregisterScene`，2 处排除标记类型名改为新命名空间。独立工程副本 EditMode `VoxelPlatformRendererTests` 62/62 通过；ParrelSync 副本 59/62，3 项失败均为克隆实例阻断 Prefab 资产写入（`NestedPrefabBakeReferencesPureFragmentPrefabWithoutIntact`、`PrefabStageBakePreservesAuthoringSources`、`SameNamedPrefabsKeepIndependentBakedMeshes`），同一测试在独立副本全部通过。主编辑器 `Assembly-CSharp` 重编译成功，仅既有 `AutoStartClient` 未使用字段警告。证据：`C:/Users/12248/AppData/Local/Temp/My3D-VoxelSimplify-20261130-173821/TestResults-voxel.xml`、`TestResults-voxel-parrelsync-clone.xml`。
- 文档与计数：`docs/VoxelPlatformRenderer.md` 的职责描述、代码锚点与脏分块链接同步；`Project_Guide.md`、`Scene_Guide.md`、`Character_Guide.md` 不再引用已删除的服务类。维护计数 `1/5 → 2/5`。

## 2026-11-30：体素平台职责与目录整理

- 平台目录按 `Data`、`Rendering`、`Collision`、`Fragments`、`Authoring`、`Destruction` 划分，`VoxelPlatformRuntime` 位于平台根目录。八个移动脚本保留原 `.meta`；烘焙排除组件保留原命名空间与类身份。依据：`Project_Guide.md:135`、`Assets/Core/Scripts/VoxelPlatform/Authoring/VoxelPlatformBakeExclusion.cs:3` 及移动文件哈希核验。
- 每个平台的 `VoxelPlatformRuntime` 直接解析命中方块并完成批量破坏；`PlatformDestructionService` 持有跨场景注册表并在命中查询中取得平台及其 ID；`VoxelPlatformManager` 提供运行期调优参数与碎块层解析。破坏顺序保持方块停用、碎块生成、旧占据关系标记、占据更新与分块刷新。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs:103`、`:195`、`Assets/Core/Scripts/VoxelPlatform/Destruction/PlatformDestructionService.cs:20`。
- `VoxelPlatformSourceSync` 统一源采集资格、源启停同步与纯碎块 Prefab 解析，采集时直接登记方块表。编辑器烘焙在导出方块记录的同次遍历中取得成功源名单，剥离仅作用于该名单；共用容器中的其他几何、其他 Renderer 和排除节点保留。依据：`Assets/Core/Scripts/VoxelPlatform/Authoring/VoxelPlatformSourceSync.cs:35`、`Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformBlockTable.cs`、`Assets/Editor/PlatformOptimization/VoxelPlatformRendererBaker.cs:172`。
- EditMode 64/64 通过，作业 `4f9aa243998849a6b99dd11288bf7b73`；PlayMode 46/46 通过，作业 `65a2051e806c4d709333cd3ab5fa4e4c`。控制台唯一 error 是重复平台注册测试通过 `LogAssert.Expect` 校验的拒绝日志。34 个冻结文件与本轮快照 SHA-256 一致，网络脚本、网络玩家 Prefab、场景与 Packages 文件保持基线。证据快照：`C:/Users/12248/AppData/Local/Temp/My3D-VoxelOrganize-9735941a14d3489bb0f74b68372578e9`。
- 当前职责与机制同步到 `Project_Guide.md`、Router、`docs/VoxelPlatformRenderer.md`；维护计数 `0/5 → 1/5`。

## 2026-11-30：攻击与相机服务及配置核验

- `Attack` 与 `ThirdPersonCamera` 保存序列化配置，每个组件独立持有对应服务，服务按 Unity 回调读取当前配置。平台破坏由 `PlatformDestructionService` 同步编排；本地攻击距离、命中层、破坏半径、射线初始容量及扩容上限集中配置在 `VoxelPlatformDestruction`。依据：`Assets/Core/Scripts/Character/Interactions/Attack.cs:46`、`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:125`、`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:62`。
- 本轮 25 个冻结文件与快照 SHA-256 一致；Roslyn 规范化比较中，7 个攻击方法体与 9 个相机方法体分别一致。依据：冻结文件哈希与方法体规范化比较输出；快照为 `C:/Users/12248/AppData/Local/Temp/My3D-ServiceSimplify-46479dfb213c420a97a445d0b0dfc990`。
- 本轮 EditMode 52/52 通过，作业 `f02a4c0d46424838b0f68c724d8b3b46`；PlayMode 46/46 通过，作业 `415b0a03527a40988370559df4c5badd`，两组均为零失败、零跳过。Unity 域重载完成，`read_console` 的 error 数为零。
- `Project_Guide.md` 的服务配置、Inspector 来源及 Prefab 相关章节对照当前实现复核，Router 同步证据路径；维护计数 `4/5 → 5/5 → 0/5`。

## 2026-11-30：禁止 internal 与 sealed 修饰符

- 访问修饰符清理：项目自有脚本（`Assets` 下排除 `XLua`、`Plugins`）中的 193 处 `internal` 全部改为 `public`，33 个无访问修饰符的顶层类型补 `public`，16 处 `sealed` 删除。清理后自有代码中 `internal` 与 `sealed` 均为零，43 个原 internal 类型成为公开类型。
- 测试同步：`VoxelPlatformRendererTests` 的 22 处反射查找改为 `BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance`，覆盖原 internal 成员；`RuntimeCollaboratorsAreInternal` 改为 `RuntimeCollaboratorsArePublic`，断言 6 个运行协作类为公开类型。
- 规则持久化：`RULES.md` 的「代码修改」新增两条禁令，禁止 `internal` 访问修饰符与 `sealed` 修饰符。
- 验证：Unity 2022.3.62f3 编译无 CS 错误；EditMode 95 项、82 通过、13 失败，PlayMode 64 项、46 通过、18 失败，失败集合与改动前基线逐项一致（基线作业 `a9ca5571a492410f8ac296301503d6d9`、`fd01af13e4b34421b934aa58d26abf15`）。既有失败为角色动画 11 项、多人场景配置 1 项、网络连接配置 1 项，PlayMode 集中在 `NetworkCharacterPresentationTests` 与 `SceneChangerInstanceTests`，均与本轮可见性改动无关。
- 维护计数：`Project/Router.md` 与本文计数 `3/5 -> 4/5`。

## 2026-11-30：平台破坏配置与同步服务

- 五项攻击与射线容量配置集中序列化在 `VoxelPlatformDestruction`，`GamePlayModule.prefab` 与 `VoxelPlatformManager` 的重复配置源移除。`DestroyFromAim` 使用本地配置，`DestroyFromRay` 与 `DestroyAt` 使用显式参数，网络接收半径沿用请求载荷。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:62`、`:170`，`Assets/Core/Scripts/Networking/Sync/NetworkDestructionManager.cs:24`。
- `PlatformDestructionService` 读取组件持有的同一份平台注册表，同步执行查询与破坏编排；射线容量在初始化时固定，首次查询分配缓冲。七个 Runtime 脚本及构建、碰撞和碎块核心脚本与基线 SHA-256 一致。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/PlatformDestructionService.cs:11`、`:20`、`:30` 及基线文件哈希对比输出。
- Unity 编译错误为零；EditMode 52/52、PlayMode 46/46 通过，作业分别为 `b80252a43f0f4190be5b012623a16298`、`8947b68285264972af440703d1fee1eb`。验证包含配置序列化往返、显式半径、缓冲上限完整查询和同步入口。基线角色动画相关的 11 项失败不属于本轮回归集合，基线作业为 `85d0213320214cd0ba8b6a26082273c5`。
- 冻结的 50 个网络与工程配置文件 SHA-256 一致；网络脚本、网络玩家 Prefab、Packages 与 ProjectSettings 内容保持基线。验证范围包括编辑器内离线与 Host，跨进程客户端和专用服务器不在本次自动回归集合中。
- `Project_Guide.md`、Router 与 `docs/VoxelPlatformRenderer.md` 同步当前职责与接口；维护计数 `2/5 → 3/5`。

## 2026-11-30：物品栏预制件归位与字体图集补齐

- `Assets/Core/Prefabs/UI/` 目录删除（`Inventory/HotbarCanvas.prefab`、`Support/InventorySlot.prefab` 及各级 `.meta`），快捷栏画布改由常驻场景持有。
- `InventorySlot.prefab` 移到 `Assets/Core/Prefabs/Inventory/`，预制件内部的槽位结构与组件引用保持原状，常驻场景中的三个槽位实例引用新路径的资源。
- `Assets/Core/UI/Fonts/AmountFont.asset` 图集补充 `2`、`4`、`5` 三个字形。
- 文档与计数：`Project_Guide.md` 的物品栏资产路径与常驻场景接线同步。Project 维护计数 `1/5 -> 2/5`。

## 2026-11-30：VoxelPlatform 单例化、运行期配置面与场景挂载

- 常驻服务：新增 `Assets/Core/Scripts/VoxelPlatform/VoxelPlatformManager.cs`（命名空间 `Core.Scripts.VoxelPlatform`，`YSingleton` 子类），挂在 `PersistentScene` 的 `Managers` 节点下。序列化字段覆盖源对象刷新间隔、碎块层名、碎块与分块对象池容量、合并缓冲容量与射线缓冲容量，这些参数只影响运行时分配与刷新节奏，不写入烘焙记录。没有常驻管理器实例时（直接播放单个玩法场景、编辑器烘焙、EditMode 测试）按默认参数执行。
- 静态与实例入口：源布局收集与启停判定保留静态入口 `HasSourceGeometry`、`CollectSourceBlocks`、`IsSourceBlockActive`，供不加载常驻层的编辑器烘焙与 EditMode 测试调用；命中反查 `TryResolveBlockPosition` 是实例方法，只在常驻层破坏结算链路经 `RequiredInstance` 调用。参数与碎块层解析入口为静态方法 `ResolveSettings`、`ResolveFragmentLayer`、`ResolveFragmentMask`，碎块层索引由实例属性 `FragmentLayer` 首次访问时解析。
- 类文件收编：删除 `Baking/VoxelPlatformSourceCollector.cs` 与 `Collision/VoxelPlatformHitResolver.cs`（含 `.meta`），逻辑并入管理器；`VoxelPlatformRenderer` 的碎块层名、层索引与层掩码静态成员移入管理器。
- 配置接入：`Rendering/VoxelPlatformMeshBuilder`、`Collision/VoxelPlatformCollisionBuilder`、`Fragments/VoxelPlatformFragments` 与 `Runtime/VoxelPlatformCombineBuffer` 的对象池与缓冲容量改读管理器设置；`Destruction/VoxelPlatformDestruction` 的射线缓冲按配置的初始容量懒分配，扩容不超过配置上限，查询掩码排除碎块层。
- 判空清理：`Runtime/VoxelPlatformBlockTable.Index` 对网格与材质各断言一次，删除 7 处调用点的网格/材质兜底；平台内死守卫按 `docs/过度防御性判空调研.txt` 的 P2/P3 与新增章节清理，`VoxelPlatformBlockDestroyer` 删除 `block == null`，`VoxelPlatformDestruction` 的标记碰撞体判空补运行时状态注释。
- 验证：Unity 2022.3.62f3 编译无 CS 错误，控制台仅既有 KCP 掉线提示；`PersistentScene` 已保存 `VoxelPlatformManager` 节点。EditMode 全量 88 项、65 通过、23 失败，失败集合为既有失败（`VoxelPlatformRendererTests` 10 项、`CharacterUpdateLoopTests` 11 项、`MultiplayerSceneConfigurationTests` 1 项、`NetworkConnectionConfigurationTests` 1 项），这些测试类不引用本轮改动的类型；`VoxelPlatformRendererTests` 单跑 45 项、35 通过、10 失败，与既有失败集合一致。
- 文档与计数：`Project_Guide.md` 的平台目录职责、烘焙流程、公开接口、运行期参数与 Inspector 配置提示同步；`Scene_Guide.md` 常驻层补 `VoxelPlatformManager` 节点与职责；`docs/VoxelPlatformRenderer.md` 的代码锚点与结构说明按最终实现校正。Project 维护计数 `0/5 -> 1/5`。

## 2026-11-26：物品栏实装（SO 事件链路、油桶物品与常驻场景接入）

- 道具与配置：新增 `Assets/Core/SO/Inventory/BarrelItemSO.asset`（`ItemSO`，名称油桶，图标为 `Assets/Core/UI/Icons/BarrelIcon.png`，堆叠上限 5）与 `InventoryConfig.asset`（快捷栏 3 格，首格 1 个油桶）。
- 拾取链路：恢复 SO 事件框架，新增 `LootEventSO` 与 `Assets/Core/SO/Events/LootEvent.asset`。`Loot` 在本地玩家进入触发器时广播 `LootEvent`，`InventoryManager` 订阅该事件后写入快捷栏；放不下的数量经 `Loot.SetQuantity` 留在掉落物上，全部拾取后由 `Loot.Collect` 移除掉落物。掉落物的道具与数量在预制体实例上配置。
- 拾取物：通用掉落物预制体为 `Assets/Core/Prefabs/Inventory/Loot.prefab`（根节点挂 `Loot` 组件、kinematic 刚体与 isTrigger CapsuleCollider，子物体 `Sprite` 在生成时显示道具图标，`InventoryManager.lootPrefab` 引用它）；油桶专用掉落物预制体为 `Assets/Core/Prefabs/Inventory/BarrelLoot.prefab`，在同一根结构上装配油桶模型（`ExplosiveBarrel` 材质）并配置油桶道具与数量，不引用 `Props/ExplosiveBarrelProjectile.prefab`。
- 物品图标：`Assets/Core/UI/Icons/BarrelIcon.png` 以 Sprite 导入并挂到 `BarrelItemSO.icon`，槽位 `ItemIcon` 内缩 10 像素，显示图标时同时保留白色描边与灰色占位底色。
- 槽位视觉：`InventorySlot` 预制体的根 Image 去掉底板 sprite 作为白色描边，新增内缩 3 像素的 `Background` 灰色半透明 Image；无图标道具不显示图标块（`InventorySlot.UpdateUI`）。
- 快捷栏：`HotbarCanvas` 根 RectTransform 缩放由 0 修正为 1，`InventorySlots` 改为屏幕底部居中（600×200、缩放 0.8），`HotBarSlots` 拉伸充满父级，Canvas sortingOrder 10；`InventoryCanvasView` 改为快捷栏专用。
- 背包清理：删除 `BackpackCanvas`、`BackpackInventorySlot`、`Ribbon`、`Scrollbar`、`ESCButton`、背包专用贴图与字体、`InventoryPanel`、`InventoryCloseButton`、`ToggleBackpackEvent.asset`；`CanvasToToggle` 移除 `Backpack`；`InventoryManager`、`InventorySlot`、`InventoryConfigSO` 移除背包槽位与参数；`Assets/Core/UI/Sprites` 目录删除。
- 场景接线：`PersistentScene` 的 `Managers` 下新增 `InventoryManager`（引用 `InventoryConfig.asset`、`LootEvent.asset` 与 `Loot.prefab`），场景根新增 `HotbarCanvas` 实例；`VoxelArena` 出生点 (5,7,5) 附近新增 3 个 `BarrelLoot` 实例；两个场景的 `SceneRoots` 同步登记新根。
- 验证：`Assembly-CSharp` 由 DotNetSdkRoslyn `csc.dll` 编译，退出码 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 警告；两个场景静态校验 0 缺失内部引用、0 重复 ID、`SceneRoots` 完整，新增预制体内部引用完整，已删除资产的 GUID 在 `Assets` 内零残留；Unity 编辑器对新资产的导入与运行期拾取、使用未在本任务内验证，未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Project_Guide.md` 的资产目录布局同步道具资产、SO 事件链、拾取物与场景接线；Project 维护计数 `4/5 → 5/5`，复核 `Project_Guide.md` 与实现一致后重置为 `0/5`；`Scene_Guide.md` 同步常驻场景与 `VoxelArena` 内容。

## 2026-11-25：迁移物品栏 UI 面板资产

- 资产：新增 `Assets/Core/Prefabs/UI/Inventory/` 的 `BackpackCanvas`（42 格滚动背包，含标题、丝带与关闭按钮）、`BackpackInventorySlot`、`InventorySlot`、`HotbarCanvas`（3 格快捷栏）；`Assets/Core/Prefabs/UI/Support/` 的 `Ribbon`、`Scrollbar`、`ESCButton`；`Assets/Core/UI/Sprites/` 的 5 张面板贴图与蘑菇图标；`Assets/Core/UI/Fonts/` 的 `AmountFont` 与 `Electronic Highway Sign SDF` 两个 TMP 字体资产及对应 ttf。复制时保留源工程 `.meta` GUID，嵌套预制体引用直接生效。
- 代码：新增 `InventoryPanel`（CanvasGroup 显隐、`ToggleCanvasEventSO` 订阅与 Tab 键切换、打开时释放光标）与 `InventoryCloseButton`（点击收起父级面板）；`CanvasToToggle` 新增 `Backpack`；新增 `Assets/Core/SO/Events/ToggleBackpackEvent.asset`。
- 适配：面板视图由源 `BackpackCanvasView` 与 `HotbarCanvasView` 换为 `InventoryCanvasView`（`showBackpack` 区分槽位来源）；槽位组件换为目标 `InventorySlot`；关闭按钮由源 ESC 脚本换为 `InventoryCloseButton`；剥离拖拽组件 `UIDrag`、`ScrollbarFix` 与金币文本；TMP 字体与着色器引用沿用目标工程 TMP 资源。
- 验证：`InventoryPanel`、`InventoryCloseButton` 与既有物品模块脚本由 DotNetSdkRoslyn `csc.dll` 编译 `Assembly-CSharp`，退出码 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 警告；新资产引用的 1698 处源工程 GUID 在目标工程全部可解析，目标工程无重复 GUID，7 个预制体的内部 fileID 引用与 ID 唯一性校验通过。Unity 编辑器导入记录显示新增预制体与事件资产导入无缺失脚本，脚本程序集编译通过；首次导入时 6 张贴图与 2 个字体文件因按文本复制损坏、2 个新 `.meta` 因缺少末尾换行解析失败，均已修复，二进制文件与源工程 SHA256 一致，全部新增 `.meta` 以换行结尾。Unity 对修复后文件的重新导入与 UI 实机验证未在本任务内执行，未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Project_Guide.md` 的资产目录布局新增 UI 面板资产条目。Project 维护计数 `3/5 → 4/5`。

## 2026-11-25：迁移物品栏与物品模块

- 迁移范围：把 `My_ARPG/Assets/Scripts/Gameplay/Inventory/` 的物品栏与物品模块迁移为 `Assets/Core/Scripts/Inventory/` 的 `InventoryManager`、`InventorySlotState`、`InventorySlot`、`InventoryCanvasView`、`Loot`，以及 `Assets/Core/Scripts/SO/` 的 `ItemSO`、`InventoryConfigSO`，并建立对应 `.meta`。源模块约 1200 行，迁移后约 550 行。
- 保留链路：掉落物实例化、玩家触发器拾取、背包放不下时剩余数量留在地上、快捷栏与背包槽位显示、左键使用、右键丢弃、堆叠上限、道具效果结算到 `StatsManager` 与临时效果到期还原。
- 剔除链路：存档（`ISaveable`、`SaveDefinition`、`SaveDataManager`、`SaveRegistry`、`SaveableService`）、商店与任务奖励（`ShopManager`、`InventorySlotsStatsSO`）、对话物品记录（`ItemHistoryManager`）、经验与金币结算、对象池（`IPoolable`、`ObjectPool`）、`LootEventSO` 事件通道。
- 适配：`Loot` 由 2D 触发器改为 3D 触发器并按 `NetworkIdentity.isLocalPlayer` 只响应本地玩家；掉落物实例化后移入 `SceneChanger` 当前玩法场景，随场景卸载销毁，非联网运行时按 `Player` 标签解析并缓存玩家根节点作为掉落原点；`BackpackCanvasView` 与 `HotbarCanvasView` 合并为 `InventoryCanvasView`，用 `showBackpack` 选择槽位来源，视图改由 `InventoryManager.InventoryChanged` 事件刷新。
- 验证：以 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 和 `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp` 编译 `Assembly-CSharp`，退出码 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告；Unity 编辑器重新导入脚本与 `.meta` 后完成程序集编译，`Library/ScriptAssemblies/Assembly-CSharp.dll` 更新于 2026-11-25 23:15:15，控制台无新增编译错误；未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Project_Guide.md` 的资产目录布局新增物品栏与道具模块条目。Project 维护计数 `2/5 → 3/5`。

## 2026-11-20：碎块实例池化与纯碎片 Prefab

- `FragmentBurst` 不再在寿命结束时销毁自身，改为通过 `Bind` 绑定的平台回收入口交还实例；`OnDisable` 取消延迟调用并把刚体停回无运动状态，再次启用时按首次记录的局部姿态复位预切片、清空速度并重新施力。
- `VoxelPlatformFragments` 增加按来源 Prefab 分池的实例池：`Take` 优先取闲置实例，池空时实例化扩容；恢复方块的 `Remove`、寿命结束的 `RecycleInstance` 与平台清理的 `Clear` 都归还实例，闲置池按 Prefab 各留 16 个实例，`Clear` 销毁整池。`FindPrefab` 在编辑器内按 `Cube_` 前缀解析到同目录 `Fragments_<材质名>.prefab`，缺失时退回原 Cube。
- 新增 4 个纯碎片 Prefab：`Fragments_stone`、`Fragments_stonebrick`、`Fragments_stonebrick_cracked`、`Fragments_stonebrick_mossy`。每个由对应 `Cube_` Prefab 复制并移除 `Intact` 及其渲染与碰撞组件，保留容器根、嵌套 `Fragments` 节点与材质覆盖。`Platform_Circle_R25.prefab` 与 `VoxelArena.unity` 的 `FragmentPrefab` 烘焙引用按 GUID 迁移到新资产，共 1976 + 11776 条，根对象 fileID 不变，旧引用归零。
- 测试：嵌套 Prefab 烘焙引用断言改为纯碎片 Prefab；新增纯碎片 Prefab 结构、实例池复用与 `Clear` 清池三项 EditMode 测试。
- 修复：回收与复用复位时不再对已处于 kinematic 状态的刚体写 `velocity`/`angularVelocity`，改为先清零速度再设置 `isKinematic`，消除 `Setting linear velocity of a kinematic body is not supported` 报错。
- 验证：`Assembly-CSharp` 与 `Core.EditorTests` 由 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 编译，退出码 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告；修复后重新编译 `Assembly-CSharp` 仍为退出码 `0`；未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`docs/VoxelPlatformRenderer.md`、`docs/VoxelPlatformBakingBenchmark.md`、`Project_Guide.md`、`Scene_Guide.md` 同步纯碎片 Prefab 与实例池机制。Project 维护计数 `1/5 → 2/5`。

## 2026-11-20：体素平台重建改为复用临时容器与运行时对象池

- `VoxelPlatformMeshBuilder` 与 `VoxelPlatformCollisionBuilder` 的 `RebuildChunk` 不再每轮分配重建容器：按材质分组的字典、分组列表与碰撞实例列表提为字段，每轮清空复用；新增 `VoxelPlatformCombineBuffer` 按实例数分桶复用 `CombineInstance[]`，缓存上限 8 个数组，归还前清空网格引用。
- 运行时生成的表面对象、碰撞对象与合并网格在分块重建时回收进池，`TakeSurfaceObject`、`TakeObject`、`TakeMesh` 优先取池，池上限 64；超出上限、平台 `Clear` 与烘焙开始前统一销毁。烘焙资产路径保持只隐藏不回收，烘焙复用池优先于运行时池。
- `ClearChunk` 只解除分块映射，不清空表面列表：烘焙把 `Surfaces` 里的列表直接存进 `BakedChunks`，清空会破坏烘焙数据。分组顺序固定为释放分组列表后再释放网格变体。
- 验证：`Assembly-CSharp` 由 Unity 2022.3.62f3 重新编译，Unity 日志无 `error CS`，`Library/ScriptAssemblies/Assembly-CSharp.dll` 时间戳 2026-11-20 16:19:06；MSBuild 对 `Assembly-CSharp.csproj` 编译退出码 `0`。EditMode 在 ParrelSync 副本 `My_3DProject_clone_0` 运行 `VoxelPlatformRendererTests` 42 项，28 通过、14 失败；14 项与 HEAD 基线一致：11 项为既有静态入口反射过期（`VoxelPlatformDestruction` 的 `ExplodeAt`、`ExplodeFromRay`、`BreakRegions` 已是实例方法），3 项为克隆内 `ParrelSyncAssetModificationProcessor` 阻断 Prefab 写入。独立工程副本基线为 31 通过、11 失败，克隆内再多 3 项阻断，通过数一致。
- 覆盖重建路径的 `BakedSurfacesAreGroupedAndReusedAcrossActivationAndDamage`、`BakeCreatesOneMergedCollisionPerSpatialChunk`、`CollisionHitLooksUpOnlyBlocksFromItsChunk` 通过。
- 文档与计数：`docs/VoxelPlatformRenderer.md` 的优化点表与代码链接、`docs/VoxelPlatformBakingBenchmark.md` 的机制依据链接、`Project_Guide.md` 的 `Runtime/` 职责同步。Project 维护计数 `1/5`。

## 2026-11-20：VoxelPlatformRuntime 按调用链拆分与 Clear 收敛

- `VoxelPlatformRuntime` 拆为编排门面与 5 个协作类：`VoxelPlatformBlockTable` 维护分块表、占据索引与尺寸统计；`VoxelPlatformChunkUpdates` 归并受影响分块并保证每个分块重建一次；`VoxelPlatformBlastTargeting` 维护世界 XZ 列索引并筛选圆形与体积候选；`VoxelPlatformBlockBreaker` 停用方块、生成碎块并刷新占据与分块；`VoxelPlatformSourceSync` 负责源布局收集、20Hz 轮询与源渲染恢复。`VoxelPlatformMeshBuilder` 与 `VoxelPlatformCollisionBuilder` 改为只依赖方块表，运行状态的构造关系不再双向引用。
- 门面实例字段由 17 个降为 9 个，唯一集合字段是三条破坏入口共用的目标缓冲；`Occupied` 只以 `IReadOnlyDictionary` 暴露。`VoxelPlatformRuntime` 的 internal 入口名称与签名、`VoxelPlatformRenderer` 与 `VoxelPlatformDestruction` 的公开接口均保持原样，未新增 public 类型。
- `Clear` 由 11 个清空语句加 5 处状态复位收敛为 6 个按对象归属的调用：源渲染恢复与源布局标记、表面/碰撞/网格变体释放、碎块回收、方块表清理、脏分块清理、世界列索引清理。6 个调用期缓冲改由各自写入方入口清空；`horizontalIndexTransform` 继续由初始化标志门控。
- `VoxelPlatformGeometry` 新增 `TransformExtents`，局部半尺寸与世界包围盒共用同一段 3×3 绝对矩阵运算；`VisibleMask` 改为读取只读占据视图。
- 测试：三处反射探针改读新结构；新增 `RuntimeCollaboratorsAreInternal`、`RuntimeClearRestoresSourceRenderingAndIsRepeatable`、`RuntimeBreakAroundWorldCenterUsesOnlyNearbyColumns`，直接覆盖内部类型可见性、`Clear` 幂等与源渲染恢复、圆形爆炸的相邻列筛选与候选列计数。
- 验证：主工程 `Assembly-CSharp` 由 Unity 2022.3.62f3 重新编译，仅保留既有 `AutoStartClient` 未使用字段警告，`Library/ScriptAssemblies/Assembly-CSharp.dll`（2026-11-20 15:05:53）包含 5 个新类型；EditMode 在独立工程副本运行 `VoxelPlatformRendererTests` 42 项，31 项通过、11 项失败。失败断言全部落在既有测试的静态入口反射语句上：HEAD 中 `VoxelPlatformDestruction.ExplodeAt`、`ExplodeFromRay`、`BreakRegions` 已是 `YSingleton` 实例方法，测试 helper 仍按 `BindingFlags.Public | BindingFlags.Static` 查找，本次改动未触碰这些 helper（测试差异零命中），失败集合与本次重构无关。ParrelSync 克隆内运行会被 `ParrelSyncAssetModificationProcessor` 阻断 3 项 Prefab 保存测试，同一套测试在独立工程副本中通过。
- 文档与计数：`docs/VoxelPlatformRenderer.md` 的索引表与代码链接、`docs/VoxelPlatformBakingBenchmark.md` 的机制依据链接、`Project_Guide.md` 的平台目录路径与 `Runtime/` 职责说明同步。Project 维护计数达到 `5/5`，复核并更新 `Project_Guide.md` 后重置为 `0/5`。

## 2026-11-19：错误输出限定编辑器，场景加载回调拆开

- 各组件与网络管理入口的错误输出统一包在 `#if UNITY_EDITOR` 内，发行版不再打印这些诊断信息，逻辑分支保持不变。
- `SceneChanger` 拆出 `OnBeforeSceneUnload` 与 `OnLoadCompleted` 两个可覆写方法，加载流程改为在完成后统一处理淡出与玩家定位。
- `InitialLoad` 的场景未分配错误拆成两条，分别报告缺失场景引用与缺失场景名。
- 相机与碎块组件的序列化字段改为特性分行格式，字段值不变。
- Project 维护计数：`4/5 → 5/5`。

## 2026-11-16：画布管理组件的必填引用改为断言

- `UIManager`：`loadEventSO` 与 `toggleCanvasEvents` 改为必填断言，`inputBindings` 保留可留空语义并断言已配置项；画布查找删除空条目判空。
- `ESCMenuManager`、`GameOverCanvasManager`、`RetryButton`、`ESCButton`、`CharacterSelectButton`、`ButtonSceneToggler` 的必填引用改为断言；必需的 `TimeManager`、`UIManager`、`NetworkCharacterManager`、`SceneChanger` 访问改用 `RequiredInstance`。
- 验证：`Assembly-CSharp` 以 Unity 2022.3.62f3 的 Roslyn 编译，退出码 `0`；`UIManager`、`ESCMenuManager`、`GameOverCanvasManager`、`ESCButton`、`ButtonSceneToggler` 的脚本 GUID 在 `Assets/Core` 的场景与 Prefab 中零命中，`RetryButton` 的 `button` 与 `retryEventSO` 引用非空。未运行 EditMode 与 PlayMode 测试。
- Project 维护计数：`3/5 → 4/5`。

## 2026-11-09：准备 xLua 与 Rider Lua 开发依赖

- 来源：Tencent/xLua 官方标签 `2.1.16_android_16kb`，提交 `cc2bfc0d79018c4a274b4fe2ff346c57586eefc1`。`Assets/XLua/` 保存运行库、生成器、Unity 默认配置、辅助模块、许可与依赖说明；Windows x64 原生库位于 `Assets/Plugins/x86_64/xlua.dll`。
- 原生库：SHA-256 为 `F80B9A5F5E70633262BC638A8656EE163F949A3FB4FE1D297D4ABC51A7EA6DAE`，与上游一致；导入范围为 Windows x64 编辑器与 Player。运行库 `Src/` 的逐文件哈希与上游一致。
- Rider：本机 `Rider2026.2/plugins/` 安装 EmmyLua2 `0.24.0.115-IDEA262` 与必需依赖 LSP4IJ `0.21.0`，插件文件与下载包逐文件哈希一致。
- 验证：Unity 2022.3.62f3 批处理执行 `ProjectXLuaDependencyCheck.Run`，退出码 `0`。日志 `C:/Users/12248/AppData/Local/Temp/codex-xlua-unity-check-20261109.log:519` 输出 `[xLua dependency check] PASS: Lua 5.3, Unity 2022.3.62f3, arithmetic, C# interop, custom loader.`。验证菜单位于 `My_3DProject/Lua/验证 xLua 环境`。
- Project 维护计数：`2/5 → 3/5`。

## 2026-11-07：编辑器回到官方 2022.3.62f3 并加入 Linux 交叉编译工具链

- `ProjectSettings/ProjectVersion.txt` 由 `2022.3.62f3c1` 改为官方版 `2022.3.62f3`。
- 包管理器默认源由 `https://packages.unity.cn` 改回 `https://packages.unity.com`。
- 新增依赖 `com.unity.toolchain.win-x86_64-linux-x86_64` 2.0.11，可在 Windows 上构建 Linux 专用服务器。
- 新增 `.vsconfig`，声明 Visual Studio 的托管游戏开发工作负载。
- Project 维护计数：`1/5 → 2/5`。

## 2026-10-28：破坏服务单例化与平台注册事件

- `VoxelPlatformDestruction` 由静态类改为 `YSingleton` 单例，查询缓冲与平台注册表改由实例持有。
- 平台注册改由 `PlatformRegister` 发布 `PlatformRegisterEventSO`，注册表按场景句柄记录并在场景卸载时清理。
- 破坏接口改为实例方法：`ExplodeAt` 接收平台局部位置、半径与平台 ID。
- Project 维护计数：`0/5 → 1/5`。

## 2026-10-27：保留 BlastEventSO 作为攻击表现通知

- `BlastEventSO` 继续表达爆炸事件，只广播攻击类型、世界位置和水平半径，不再中转网络请求。
- Project 维护计数达到 `5/5`；复核 Project Guide 中事件资产职责、音频请求链、NetworkPlayer 组件顺序和 Prefab 职责说明与实现一致，重置为 `0/5`。


## 2026-10-27：统一音效请求入口与管理器分发

- `FeedbackEventSO` 作为跨模块音效请求入口，载荷 `AudioRequest` 包含音效类型和可选世界坐标。
- `AudioPlayerManager` 统一订阅并负责本地播放，联机时将请求交给本地玩家的 `NetworkAudioPlayer`；网络组件只负责 Command/RPC 转发。
- 常驻场景把请求事件配置在 `AudioPlayerManager`，`AudioTriggerManager` 只发布请求。
- 验证：静态检查请求调用点、场景与 Prefab 序列化引用及权威文档；未运行 Unity 编译或测试。
- 维护计数：`3/5 → 4/5`。

## 2026-10-20：触发器广播开局事件

- 广播：`VoxelPlatformBlastTrigger` 增加 `gameStartEventSO` 字段，`OnTriggerEnter` 内先 `OnEventRaised()` 再调用 `Fire()`，订阅方在平台状态改变前收到通知；字段留空时只做破坏结算。
- 场景：`Assets/Core/Scenes/VoxelArena.unity` 的 `GameStartTrigger` 引用 `Assets/Core/SO/Events/GameStartEventSO.asset`。
- 清理：删除孤儿资产 `Assets/Core/SO/Events/BoolEventChannel.asset` 及其 `.meta`。其 `m_Script` 指向的 `BoolEventChannelSO` 脚本已不存在，删除前该资产 GUID 与脚本 GUID 在全工程只有自身引用，工程里仅剩这一处 missing script。
- 验证：Unity 2022.3.62f3c1 编译 0 错误，强制刷新后控制台无工程错误与警告；场景内该组件字段解析到该资产。
- 维护计数：`2/5 → 3/5`。

## 2026-10-19：新增按体积批量破坏与触发器结算

- 接口：`VoxelPlatformRenderer.BreakBlocks(IReadOnlyList<Vector3>)` 按平台局部中心批量破坏，`BreakBlocksIn(IReadOnlyList<VoxelPlatformBlast>)` 破坏与世界空间体积相交的方块；两者在一次调用内只重建一次受影响分块，重复覆盖的方块只处理一次。
- 判定：方块一侧取旋转后的世界包围盒，整数 90 度旋转时与方块本身重合；标记碰撞体取世界包围盒，`SphereCollider` 按缩放后的半径判定。
- 有碰撞时长：`collisionDuration` 随 `BreakBlocks`、`Break` 与 `VoxelPlatformBlastTrigger` 逐层传入，指定碎块从生成起保持碰撞的时长，到期后关闭碰撞；省略时沿用 Prefab 的 `FragmentBurst.escapeTime` 无碰撞窗口，准心攻击的单块破坏路径不变。
- 触发：`VoxelPlatformBlastTrigger` 挂在带触发器碰撞体的物体上，`OnTriggerEnter` 时把 `regions` 里的标记碰撞体交给 `VoxelPlatformDestruction.Break`，同步完成破坏，不依赖每帧轮询；`regions` 留空时使用子物体上的碰撞体，`oneShot` 只响应第一次触发。
- 结算：`Break` 在调用栈内遍历登记的平台，每个平台只合并一次受影响分块；平台在启用时登记、停用时注销，结算不扫描场景。
- 重构：单块破坏改为经由批量路径，`SetBlockActive` 拆出 `TryGetBlock` 与 `RestoreBlock`，原有接口与返回值语义保持不变。
- 验证：`Assets/Core/Scripts/Environment/` 与 `Attack.cs` 按 Unity 2022.3.62f3c1 的 `UnityEngine`、`UnityEditor` 模块和 `Library/ScriptAssemblies/Assembly-CSharp.dll` 编译通过，0 错误。
- 维护计数：`1/5 → 2/5`。

## 2026-10-19：新增碎块专用层

- 层：`ProjectSettings/TagManager.asset` 的用户层加入 `Debris`，碎块实例在 `VoxelPlatformFragments.Spawn` 时把整棵子树切换到该层；层名由 `VoxelPlatformRenderer.DebrisLayerName` 提供，工程里找不到该层时碎块保持原有层。
- 物理：`DynamicsManager.asset` 的层碰撞矩阵全开，碎块与角色、平台、其他碎块的碰撞关系保持不变，该层只作用于射线查询的掩码。
- 验证：与 Character 域同一次编译通过，0 错误。
- 维护计数：`0/5 → 1/5`。

## 2026-10-16：全局音频系统与音频触发链路

- 播放：`AudioPlayerManager` 单例按 `AudioType` 从 `AudioConfigSO` 取片段，交给 `AudioPlayer` 对象池播放；背景音乐使用独立音源做淡入淡出，场景加载完成时播放加载音效。
- 资源：配置资产为 `Assets/Core/SO/Audio/AudioConfig.asset`，音效与背景音乐素材位于 `Assets/Materials/SFX/`。
- 触发：`AudioTriggerManager` 把音频类型、来源对象与世界坐标封装为 `FeedbackMessage`，经 `FeedbackEventSO` 广播。
- 入口：输入资产新增 `Test` 动作并绑定反引号键，`CharacterInputReader.TestPressed` 暴露该动作。
- 测试：新增 `Assets/Tests/Editor/AudioPlayerTests.cs`。
- 计数：`1/5 → 2/5`。

## 2026-10-13：配置角色共享动画逻辑与覆盖资产

- `Assets/Core/Animations/Characters/娜娜莉（华丽飞踢）.overrideController` 与 `娜娜莉（学园之星）.overrideController` 共用 `Assets/Core/Models/Resources/CharacterLocomotion.controller`，各绑定 22 个有效动画片段。
- 两个 Local、两个 Sync 和两个模型目录 Prefab 的 Animator 引用对应覆盖资产，Root Motion 关闭。角色动画片段通过覆盖资产 Inspector 配置，混合树和跳跃转换通过共用 Controller 的 Animator 窗口配置。
- `NetworkPlayer` 保存运动参数，模型挂载与切换绑定已配置的 Animator，保留根运动驱动。共用覆盖资产由资源系统管理，多个 Animator 独立保存参数。
- 验证：`Core.EditorTests` 34/34，`Core.Networking.PlayModeTests` 12/12，132 个槽位引用匹配迁移基线，六个 Prefab 的 30 项实际动画播放检查通过。证据见 `Logs/AnimatorEditorConfig/Verification.json`。
- Character、Project 两域 Guide 与 Router 同步，Project 维护计数为 `3/5`。

## 2026-10-11：修复三渲二着色器 LOD 交叉淡化的编译错误

- 根因：`NiloToonShared.hlsl` 的 `AlphaClipAndLODTest` 调用 `LODFadeCrossFade()`，而该函数只由 URP 的 `LODCrossFade.hlsl` 声明，本目录 5 个 HLSL 头文件都没有包含它。编译 `LOD_FADE_CROSSFADE` 变体时报 `undeclared identifier 'LODFadeCrossFade'`，位置 `Assets/Core/Shaders/Toon/NiloToonShared.hlsl(497)`，平台 d3d11。`ToonLit.shader` 的 ForwardLit、Outline、ShadowCaster、DepthOnly、DepthNormalsOnly 五个 Pass 都声明了 `#pragma multi_compile_fragment _ LOD_FADE_CROSSFADE`，该变体在播放器构建期参与编译。
- 修复：`NiloToonShared.hlsl` 按 URP `LitForwardPass.hlsl`、`ShadowCasterPass.hlsl` 的写法，在 `LOD_FADE_CROSSFADE` 定义时条件包含 `Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl`；`ShadeFinalColor` 在 `InitializeSurfaceData` 之后调用 `LODFadeCrossFade(input.positionCS)`，ForwardLit 与 Outline 两个颜色 Pass 的淡化裁剪因此与三个深度、阴影 Pass 一致。
- 验证：修复后 Unity 重新导入，`ToonLit.shader` 的 8 个变体（ForwardLit、Outline、ShadowCaster、DepthOnly 的顶点与片元程序）编译 `ok=1`，编译记录里没有指向该文件的报错行。同一工程、同一 URP 14.0.12 与 d3d11 平台下，URP 内置 `Lit` 的 `LOD_FADE_CROSSFADE` 变体（ForwardLit 4 个、ShadowCaster、DepthOnly、DepthNormals）编译 `ok=1`，同款包含方式与两个着色器共用的 `#pragma target 2.0` 组合可用。修复前的 22 条失败记录全部指向第 497 行，修复后没有出现指向新调用点的记录。
- 文档与计数：`Assets/Core/Shaders/Toon/THIRD_PARTY_NOTICES.md` 的改动清单补上该项。Project 维护计数 `1/5 -> 2/5`。

## 2026-10-11：新增运行时程序集 Core.FrameWork.StateMachine

- 变更：新增 `Assets/Core/Scripts/StateMachine/Core.FrameWork.StateMachine.asmdef`，收纳 `HierarchicalState.cs` 与 `HierarchicalStateMachine.cs`。该程序集为纯 C#，不引用 `UnityEngine`，`autoReferenced: true`，无 `references`，是工程内唯一的运行时自建程序集。预定义程序集 `Assembly-CSharp` 因此无法引用它，测试程序集需要直接引用业务类型时须走独立程序集。
- 引用关系：`Assembly-CSharp` 自动引用该程序集，业务代码可直接 `using Core.My_FrameWork.Scripts.StateMachine;`；`Assets/Tests/Editor/Core.EditorTests.asmdef` 的 `references` 为 `["Core.FrameWork.StateMachine"]`，测试可直接继承并实例化框架类型。
- 验证：Unity 强制刷新后 Console 为 0 错误、0 警告，业务代码与测试程序集两侧均编译通过；`Core.EditorTests` 27 个测试全部通过。
- 文档与计数：`Project_Guide.md` 的「资产目录布局」补充该程序集与上述引用约束。Project 维护计数 `0/5 → 1/5`。

## 2026-10-11：同步两套学园之星裙摆配置与碰撞组件

- Local、Sync 两套学园之星 Prefab 的 8 条裙摆 DynamicBone 起点为 `_002`，阻尼 `0.75`、弹性 `0.8`、刚度 `0.94`、平移跟随 `0.8`、粒子半径 `0.006 m`，前四项分布曲线为常数 `1`。
- 每套左右大腿各有 1 个 Outside 胶囊，X 轴、中心 `(-0.18217, 0, 0)`、半径 `0.065 m`、高度 `0.36 m`，裙摆只引用骨盆和两侧大腿。每套共 28 个 DynamicBone、8 个 Collider。
- 验证：两套各 22 个配置片段，每片段 180 帧，共 7920 帧，实际播放片段不匹配为零。裙腰相对动画姿势偏转为 `0°`，待机裙边最大偏移约 `7 mm`，组合运动测试最大下缘偏移 `7.3 cm`。常驻场景实例已继承新配置，Unity Console 为 0 错误、0 警告。
- 技术边界：抬腿画面存在局部穿模，骨端胶囊最大残留穿透约 `3.76 cm`。维护计数保持 `0/5`。
- 证据位于 `Logs/SkirtFix_20261011/`。

## 2026-10-11：固化华丽飞踢 Avatar 映射并同步嘴部修复事实

- 根因与修复：华丽飞踢 FBX 的自动 Humanoid 映射将脸部控制根 `mouth` 映射为 `Jaw`。实际待机动画使嘴部旋转 `10.28555°`，同姿势蒙皮对照显示最大向下位移 `0.0118413 m`；移除 Jaw 映射后，嘴部旋转与该骨骼引起的顶点差均为零。修复在模型导入层完成，没有运行时骨骼覆盖代码。
- 配置事实：`Assets/Core/Models/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta` 保持 `animationType: 3`，保留其余 54 项人形映射并显式保存 351 项骨架描述，`autoGenerateAvatarMappingIfUnspecified: 0`。导入后的 `Avatar.isValid`、`Avatar.isHuman` 均为真，Jaw 映射数为零。
- 引用事实：模型 GUID 保持 `f75e3b29cf8cbb4458c41c2184aeb2da`。`CharactersForLocal/娜娜莉（华丽飞踢）.prefab` 与 `CharactersForSync/娜娜莉（华丽飞踢）_Sync.prefab` 的 `m_Avatar` 引用该 GUID 的 `fileID: 9000000`。
- 验证：两套 Prefab 各播放全部 22 个配置片段、88 个采样点，共 176 个；嘴部旋转与嘴部引起的蒙皮差均为零，动画片段不匹配为零，身体动画正常求值。按实际配置调用项目 `CharacterAnimator.Initialize` 后各推进 120 帧，实际待机片段 `Idle_Wait_A` 的最大嘴部旋转仍为零。Unity Console 为 0 错误、0 警告。过程证据见 `Logs/MouthAnimationFix_20261011.md`。
- 维护复核：计数 `4/5 -> 5/5`。FBX 显式映射、自动映射开关、模型 GUID 与两套 Prefab 引用已复核，Project Guide 和 Router 补齐，Unity 与 Guide 所列相关包版本一致。完成复核更新后计数重置为 `0/5`。

## 2026-10-11：接入 URP 14.0.12 并实装三渲二着色器

- 管线：`Packages/manifest.json` 加入 `com.unity.render-pipelines.universal: 14.0.12`。`Packages/packages-lock.json` 的解析结果为 `universal`、`core`、`shadergraph` 均 `14.0.12`，另有 `universal-config: 14.0.10`、`burst: 1.8.21`、`mathematics: 1.2.6`、`settings-manager: 2.1.0`。Unity 自动生成 `Assets/UniversalRenderPipelineGlobalSettings.asset`。
- 编译隔离：`Assets/ToonEditor/Core.Toon.Editor.asmdef` 用 `versionDefines` 把引用 `UnityEngine.Rendering.Universal` 的编辑器脚本隔离在 `MYPROJECT_URP_PRESENT` 宏内，`expression: [14.0,999.0]`。URP 14.0 及以上存在时宏自动定义。
- 着色器：`Assets/Core/Shaders/Toon/` 下有 `ToonLit.shader` 与 5 个 HLSL 头文件，源自 `UnityURPToonLitShaderExample`，MIT，出处与改动清单见同目录 `THIRD_PARTY_NOTICES.md`。相对上游修正三处：补上 `.shader` 已声明但 `CBUFFER` 缺失的四个光照参数并接进方程；描边 ZOffset 遮罩改用 `_BaseMap_ST` 变换后的 uv 采样；混合模式读取 `[_SrcBlend] [_DstBlend]`，默认值保持 `One Zero`。
- 草地风动画：着色器含 `_UseGrassWind` 系列参数，按世界坐标做相位、顶点 Y 做高度权重，用双正弦叠加。
- 编辑器工具：`Assets/Core/ToonEditor/` 下三个脚本，菜单入口 `My_3DProject/三渲二/`。`UrpAssetSetup` 先把 `UniversalRendererData` 建出来落盘再读回其序列化内容，用它自身填好的运行时着色器列表创建管线资产。`ToonMaterialConverter` 处理 `Standard` 与 `Nature/SpeedTree*`，跳过 `Assets/Plugins/`，原材质备份到 `.toon-migration-backup/`。`GrassWindMaterialSetup` 按映射生成开启风动画的草地材质副本。
- 工程事实：材质 139 个，插件 101 个，需迁移 38 个，角色 23、草地 9、树与枝 6；23 个角色材质与 13 个植被材质声明了 `_Cutoff = 0.5` 一类取值，4 个材质为半透明；植被中的 9 个草地材质用 `Nature/SpeedTree`，fileID 51；四个场景均无烘焙光照数据；`Assets/Core` 下 53 个 C# 文件全量扫描，0 处使用 `OnRenderImage`、`Graphics.Blit`、`CommandBuffer`、`RenderingPath` 等管线相关 API。
- 记录位置：着色器与迁移步骤的完整说明放在 `Assets/Core/Shaders/Toon/TOON_MIGRATION.md`，随资产一起版本控制。
- 遗留事实：两个玩法场景的 TerrainData 无任何 TerrainLayer 引用，9 个草地材质未被任何资产引用，地形与草地不出画，需要自行绘制。`My_3DProject_clone_0` 是 ParrelSync 克隆工程，其 `Assets` 是指向主工程的 Junction 软链接，`Packages` 与 `ProjectSettings` 独立，需单独加 URP 依赖并重做管线绑定。
- 维护计数保持 `4/5`。

## 2026-10-10：清理运动同步残留组件与孤儿事件资产

- `NetworkPlayer.prefab` 的根节点为 6 个组件：`Transform`、`NetworkIdentity`、`NetworkTransformReliable`、`CharacterController`、`PlayerCharacterController`、`NetworkCharacterSync`，顺序未变、末尾为 `NetworkCharacterSync`。fileID `7814609285416083721`、GUID `0b9dca0ce9ed4d9094a8df5c8901df22` 的 Missing Script 记录及其 `m_Component` 引用已删除。
- `Assets/Core/SO/EventSOs/BoolEventChannel.asset` 及其 `.meta`、变空的 `EventSOs/` 目录已删除。其脚本 `BoolEventChannelSO.cs` 在提交 `a148055` 中删除，资产 GUID `0ae334929aa1e354d818f91aeeac1bc9` 在全工程零引用，`AddressableAssetsData` 无该路径规则。
- `UnityRuntime_Guide.md` 补记 Build Settings 第 4 项 `MultiplayerSampleScene 1.unity` 及两张图互为往返传送的关系；`Router.md` 移除已失效的 `Assets/Core/SO/EventSOs/` 证据路径与并发资源。
- 验证：`Assets/Core` 脚本引用 213 处，缺失脚本 GUID 归零；Prefab 内部 7 个锚点引用无悬空。
- 维护计数 `3/5 -> 4/5`。

## 2026-10-10：角色功能路径与资产待处理项同步

- Router 与 Guide 更新角色功能目录，移除当前入口中 `Character/Runtime/` 路径；原 Networking 路径保留。11 个迁移脚本 GUID 对照 `HEAD` 一致。
- 主编辑器 EditMode 10/10 通过。本次纯文档维护，计数保持 `3/5`。

## 2026-10-08：常驻场景显式绑定单机相机组件

- `PersistentScene` 的管理器有三组相机组件引用，绑定“娜娜莉（学园之星）”内的 `Main Camera`；源组件 fileID 经编辑器查询确认，角色 Prefab 未改写。
- 场景测试覆盖引用可解析、停用后可恢复、未配置对象不受切换影响。EditMode 8/8；PlayMode 网络与相机任务成功，完成 49 项、未报告失败；控制台无错误。
- 新场景相机需要显式配置。维护计数 `2/5 -> 3/5`。

## 2026-10-08：绑定场景单机角色引用

- `PersistentScene` 的 `NetworkCharacterManager.standalonePlayer` 绑定现有“娜娜莉（学园之星）”实例根，fileID `2132654451`，对象名与 Prefab 未改动。
- 主编辑器重新加载磁盘场景后，引用非空、指向该场景角色、停用后恢复和不影响未引用角色的测试通过；EditMode 7/7、网络表现 PlayMode 9/9，无失败或跳过。
- 维护计数 `1/5 -> 2/5`。

## 2026-10-08：脚本目录重组后的路径同步

- 证据：`Assets/Core/Scripts/Camera/Runtime/`、`Assets/Core/Scripts/Character/`、`Assets/Plugins/DynamicBone/` 的实际磁盘清单；Unity Console 0 error；PlayMode 49/49 与 EditMode 5/5 通过。
- 相机脚本移入 `Assets/Core/Scripts/Camera/Runtime/`，角色脚本目录 `Movement/` 更名 `Character/`，第三方 `DynamicBone` 移入 `Assets/Plugins/`（无 asmdef，编译进 `Assembly-CSharp-firstpass`）。移动连同 `.meta` 一起执行，脚本 GUID 不变，编辑器内实测三个含相机的 Prefab 与角色 Prefab 的组件引用正常解析。
- 序列化字段、Prefab 与场景内容均未改动，本次只同步 `Router.md` 的证据路径与并发资源，不增加维护计数。

## 2026-10-08：相机运行时拆分与资产兼容验证

- 证据：主编辑器 `My_3DProject@6d686e37950b774c` 的编译、Console、PlayMode 49/49、EditMode 5/5，以及两个本地角色 Prefab 的实时 `SerializedObject` 检查；测试无失败或跳过。
- `ThirdPersonCamera` 的 17 个序列化字段及脚本 GUID 不变；两个 Prefab 的 `targetRotateSmooth=15`、`targetRotateSpeed=360`，四个辅助类不作为组件，场景与 Prefab 未改动。
- 父级转向耦合、最终候选避让和光标生命周期已修复；独立复审后补充外部解锁再捕获、起始重叠安全退出及双墙裁剪回归。
- 维护计数 `0/5 -> 1/5`。

## 2026-10-08：Addressables 配置目录

- 证据：Unity 编辑器 `My_3DProject@6d686e37950b774c` 的实机探针读取 `AssetDatabase.GUIDToAssetPath`、`AddressableAssetSettingsDefaultObject.Settings`、`ConfigFolder` 与 `GetContentStateBuildPath`，以及 `Assets/Plugins/AddressableAssetsData/` 的磁盘清单。
- Addressables 配置位于 `Assets/Plugins/AddressableAssetsData/`，随工程一起入库。
- 插件按 GUID 解析配置，设置对象、两个分组与 `BuildScriptPackedMode` 正常解析，Console 0 error。
- `ConfigFolder` 与 `GetContentStateBuildPath()` 指向 `Assets/Plugins/AddressableAssetsData/`，与 `Windows/addressables_content_state.bin` 的位置一致。
- 目录迁移步骤与缓存求值条件写入 `Project_Guide.md` 的 Addressables 章节，`Router.md` 补充证据路径与并发资源。
- 维护计数保持 `0/5`。

## 2026-10-08：切换到 Input System 后端并记录旧输入边界

- 证据：`ProjectSettings/ProjectSettings.asset` 的 `activeInputHandler: 1`，编辑器内 `SerializedObject` 实时读取同为 `1`；`Assets/Core/Input/`；全 `Assets` 旧输入 API 扫描；构建场景表。
- Active Input Handling 为 `Input System Package (New)`；`ProjectSettings/InputManager.asset` 的旧轴定义保留，项目脚本读取 Input System。
- 全 `Assets` 扫描 639 个 `.cs` 文件：`Assets/Mirror/` 下 27 个文件使用旧输入 API，其中运行时组件 `Components/GUIConsole.cs`、`Components/Profiling/ToggleHotkey.cs`、`Components/Profiling/RemoteStatistics.cs` 未被 `Assets/Core`、`Assets/FrameWork` 的场景、Prefab 或脚本引用；Build Settings 只包含 4 个 `Assets/Core/Scenes` 场景。
- `PersistentScene` 的 `EventSystem` 使用 `InputSystemUIInputModule` 与默认 `CursorLockBehavior`，`OutsideScreen`。
- 维护计数 `4/5 -> 5/5`；达到阈值后复核 `Project_Guide.md` 与实际配置并更新该文档，计数归零 `0/5`。

## 2026-09-30：修复单机表现与联机第三角色

- `NetworkCharacterManager` 在 `NetworkClient.isConnected` 后禁用 PersistentScene 的单机角色和相机，连接重试阶段保留单机表现。
- `PlayerCharacterController` 使用同一连接完成条件限制输入，未连接时单机重力不因 KCP 重试暂停。
- 无服务端验证单机角色自然落地并保持唯一活动场景相机；双编辑器验证每端仅显示两个网络角色。
- `Core.EditorTests` 为 4/4 通过。

## 2026-09-30：修复联机出生高度与相机归属

- 修正 `PersistentScene` 的本地角色 Prefab 根引用和两个 `NetworkStartPosition`，出生点位于 `TerrainCollider` 上方约 `0.2m`。
- `NetworkCharacterManager` 在 Additive 场景加载后重新禁用非网络 Camera、`ThirdPersonCamera` 和 `AudioListener`。
- 通过 Unity MCP 重建 `Server_12_7`，再以两个 Unity 编辑器连接验证；本地角色稳定落地，只有本地网络角色相机启用。

## 2026-09-30：确认玩家 Prefab 与本地模型目录配置

- `NetworkManager.playerPrefab` 为玩家网络根 Prefab；`PersistentScene` 中的 NetworkManager 实例保持启用。
- `PersistentScene/Managers/NetworkCharacterManager.characterPrefabs[]` 使用 `NetworkCharacterSync` 的角色编号加载 `CharactersForSync` 远程角色，角色内的 `ThirdPersonCamera` 和 Animator 不迁移到网络根对象。
- `NetworkManager.prefab` 默认关闭 `autoConnectInEditor`，避免单机编辑器 Play 被自动连接流程干扰；联机仍可通过 HUD 或显式启动 Host。
- 在 Unity 实例 `My_3DProject@6d686e37950b774c` 中完成 Host、模型切换和截图验证。

## 2026-09-29：更新为当前联机入口与玩家同步方案

- 联机入口为 `PersistentScene`，`onlineScene` 指向 `MultiplayerSampleScene`，Build Settings 同时启用两者。
- NetworkManager 的玩家 Prefab 为 `Assets/Core/Prefabs/CharactersForSync/娜娜莉（华丽飞踢）.prefab`。
- `AutoStartClient` 使编辑器和普通客户端连接 `127.0.0.1`，每 3 秒重试，批处理和已启动网络端不重复连接。
- `PlayerCharacterController` 为普通 `MonoBehaviour`，通过可选 `NetworkIdentity` 限制联机输入归属；`NetworkTransformReliable` 使用 `ClientToServer`。
- 客户端 `Client_5_0`、服务器 `Server_7_0` 构建成功；服务端配合编辑器验证角色移动约 `2.82m` 且 2 秒后未回弹，Console 0 error。

## 2026-09-29：整理脚本目录

- 证据：`Assets/Core/Scripts/` 目录现状、Unity Console 编译 0 error。
- `BoolEventChannelSO.cs` 位于 `Assets/Core/FrameWork/Scripts/SO/`，GUID 与资产绑定保持完好。
- `Networking/` 3 个 Mirror 脚本保持原位，被 `Player_Network.prefab` 和 `LobbyScene.unity` 按 GUID 引用。

## 2026-09-29：安装 Mirror 并建立联机链路

- 证据：`Assets/Mirror/` 96.11.2、`LobbyScene.unity`、`Player_Network.prefab`、`Assets/Core/Scripts/Networking/` 三个脚本、构建产物、连接日志。
- Mirror 96.11.2 安装进工程；`LobbyScene` 含 NetworkManager 与 KcpTransport 7777；Build Settings 场景表配置为 LobbyScene 与 MultiplayerSampleScene。
- 新增脚本：`NetworkPlayerController`、`LocalPlayerCamera`、`AutoStartServerBuild`。
- 构建客户端 `Client_3_0` 与专用服务器 `Server_3_0`；双客户端连接服务器验证通过。
- 连接地址使用 `127.0.0.1`：`localhost` 解析为 `::1`，服务器 KCP socket 降级为 IPv4 绑定时握手包丢失。
- 新增 `UnityRuntime/Mirror_KCP_Config.md`。维护计数 `3/5`。

## 2026-09-29：清理网络退役后的场景与资产

- 证据：`MultiplayerSampleScene.unity`、角色 Prefab、`Assets/Core/Scripts/` 目录状态。
- 场景删除 `NetManager`、`PlayerPositionManager` 节点；角色 Prefab 剥离 `SyncCharacter` 组件引用。
- 删除损坏资产 `ConnectResultChannel.asset`。

## 2026-09-20：建立 Unity 运行时权威指南

- 证据：Unity 版本、Packages、Build Settings、场景、Prefab 和事件资产。
- 记录了场景层级、Prefab 分工、事件资产和构建场景状态。
