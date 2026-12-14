# Character 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-12-14：落地过渡允许起跳中断

- `Assets/Materials/Models/Resources/CharacterLocomotion.controller` 的 Jump → Grounded 转换把中断源从无改为目标状态，落地过渡期间再次起跳时由 Grounded 上的起跳转换当帧中断返回过渡，不再等待过渡播完；过渡时长、Exit Time 与中断有序设置保持不变。依据：`Assets/Materials/Models/Resources/CharacterLocomotion.controller:1385`。
- 两份完整角色 Prefab 的根 Animator 更新模式从物理步进改为 Normal，动画在 Update 阶段采样，与 Update 中写入的运动和接地信号同帧；跑动中连续起跳不再因物理固定步长采样错过仅一帧的落地信号。依据：`Assets/Core/Prefabs/Characters/娜娜莉（学园之星）.prefab:18679`、`Assets/Core/Prefabs/Characters/娜娜莉（华丽飞踢）.prefab:17660`。
- 验证：`git diff --check` 退出码 `0`；与 `HEAD` 逐行比较，控制器仅中断源字段 1 行差异，两份角色 Prefab 各仅 Animator 更新模式字段 1 行差异。目标转换条件仍为 `Grounded == true`，反向 Grounded → Jump 转换保持中断源无。主代理独立验收：Unity 2022.3.62f3 临时平地工程使用工程控制器的同哈希副本、10 份同哈希脚本与 `Jmp_Base_B`，单机与网络玩家两组碰撞参数 × 原地/跑步/冲刺 × 30/60/120 FPS × 落地后第 1、2、4、8 帧共 72 组均再次起跳当帧开始切回 Jump、轨迹不变，单跳与空中连按 18 组对照一致；该验收不是完整联机实测。
- 跑动连跳复验使用 Unity 2022.3.62f3 独立平地工程的 Play Mode。运动层持续接收前进输入，分别按固定间隔和落地后一帧模拟按下跳跃。120 FPS 下，按物理步长采样的对照组在第 189 帧落地、第 190 帧再次起跳时沿用上一跳的播放进度。两份实际角色 Prefab 在 30、60、120 FPS 下共记录 178 次再次起跳，均在当帧进入新一轮 Jump 过渡。八处骨骼同时保持姿势最长一帧，最低前进速度为 6.8 米/秒。无头测试强制动画持续求值，覆盖本地运动与动画时序。
- 维护计数：`0/5 → 1/5`。

## 2026-12-14：起跳、跑步与受伤音效

- 新增 `Assets/Core/Scripts/Character/Presentation/CharacterAudioEmitter.cs`，挂在 `Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab`。组件读取 `PlayerCharacterController.CurrentMotion` 的相邻两帧，在 `Rising` 边沿请求 `AudioType.Jump`，在 `Run`/`Sprint` 期间按间隔请求 `AudioType.Run`，并订阅 `PlayerDamagedEventSO` 请求 `AudioType.Hurt`。依据：`Assets/Core/Scripts/Character/Presentation/CharacterAudioEmitter.cs:57`、`:79`、`:89`、`:109`；`Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab:76`。
- 请求经 `FeedbackEventSO` 交给 `AudioPlayerManager` 的对象池播放，联机时沿用 `NetworkAudioPlayer` 的 Command 与 ClientRpc 转发。依据：`Assets/Core/Scripts/Character/Presentation/CharacterAudioEmitter.cs:115`、`Assets/Core/Scripts/Audio/AudioPlayerManager.cs:126`。
- 验证：Unity 2022.3.62f3 于 18:18 重新编译 `Assembly-CSharp` 与 `Core.EditorTests`，`Editor.log` 无 `error CS`；新增 `AudioEventRoutingTests`、`CharacterAudioEmitterTests` 编译通过，未在 Test Runner 执行。csc 按 `Assembly-CSharp.rsp` 与 `Core.EditorTests.rsp` 编译到临时目录，退出码均为 `0`。
- 维护计数：`4/5 → 5/5`。达到阈值后复核角色链路、运动状态、输入、相机、准星交互与验证覆盖章节，除音频条目按当前实现更新外结论为 `reviewed-no-change`，计数重置为 `0/5`。

## 2026-12-14：快捷键与投掷输入

- `Assets/Core/Input/PlayerControls.inputactions` 提供三个槽位动作，`Assets/Core/Scripts/Gameplay/Interactions/Attack.cs` 统一处理本地输入与预览。
- Unity PlayMode 任务 `a54f397cbdb944c9a0222795b3d7bb8d` 通过 20 项，`NumberKeysSelectAndThrowWithoutCrosshairAttack` 覆盖数字键、投掷互斥和半径快照。
- 维护计数：`3/5 → 4/5`。

## 2026-12-12：仰视升高起点默认取观察焦点

- `ThirdPersonCamera.lookUpBase01` 默认取观察焦点：平视时镜头停在焦点高度、视线穿过焦点，角色头顶落在画面中心；仰视时从焦点升到碰撞体顶部，俯视时在焦点上按轨道抬高。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:51`。
- 验证：以 Unity 2022.3.62f3 的 `DotNetSdkRoslyn\csc.dll` 按 `Assembly-CSharp.rsp` 与 `Core.Camera.PlayModeTests.rsp` 编译到临时目录，退出码均为 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 的相机与移动方向同步；Character 维护计数 `2/5 → 3/5`。

## 2026-12-12：仰视升高改为脚部平面到碰撞体顶部的折中

- `CameraOrbitState.Advance` 增加升高起点参数：仰视时从脚部平面与焦点之间的起点升到碰撞体顶部，平视与俯视时在同一起点上按轨道抬高，起点下限仍是脚部平面；没有高度范围时保持原轨道。依据：`Assets/Core/Scripts/Camera/CameraOrbitState.cs:41`–`:57`。
- `ThirdPersonCamera` 新增 `lookUpBase01`（`0` 取碰撞体底面、`1` 取焦点），并把碰撞体底面与顶面同时传给轨道。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:48`–`:51`、`:217`–`:235`。
- 测试改为 `CameraRotationMathTests.UpwardPitchRaisesTheEyeFromTheBaseToTheColliderTop`、`CameraRotationMathTests.LevelViewSitsAtTheLookUpBase` 与 `ThirdPersonCameraBehaviourTests.UpwardLookRaisesCameraToColliderTop`；抬高路径用例把升高起点压到碰撞体底面。依据：`Assets/Tests/PlayMode/Camera/CameraRotationMathTests.cs:107`、`:124`；`Assets/Tests/PlayMode/Camera/ThirdPersonCameraBehaviourTests.cs:101`、`:119`。
- 验证：以 Unity 2022.3.62f3 的 `DotNetSdkRoslyn\csc.dll` 按 `Assembly-CSharp.rsp` 与 `Core.Camera.PlayModeTests.rsp` 编译到临时目录，退出码均为 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 的相机与移动方向、验证覆盖两节同步；Character 维护计数 `1/5 → 2/5`。

## 2026-12-12：仰视改回降到脚部平面

- `CameraOrbitState.Advance` 去掉仰视竖直取反与碰撞体顶部上限，恢复按轨道下沉并用脚部平面下限夹取；仰视到竖直时镜头降到碰撞体底面，水平偏移收拢到正上方。依据：`Assets/Core/Scripts/Camera/CameraOrbitState.cs:39`–`:45`。
- `ThirdPersonCamera` 只从目标根节点碰撞体的底面取脚部平面，不再读取顶面。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:216`–`:223`。
- 测试改为 `CameraRotationMathTests.UpwardPitchDropsTheEyeToTheFeetPlane`、`CameraRotationMathTests.HeightLimitStillLiftsTheEyeWithoutUpwardPitch` 与 `ThirdPersonCameraBehaviourTests.UpwardLookDropsCameraToFeetPlane`。依据：`Assets/Tests/PlayMode/Camera/CameraRotationMathTests.cs:107`、`:123`；`Assets/Tests/PlayMode/Camera/ThirdPersonCameraBehaviourTests.cs:118`。
- 现状核对：`CharacterRig.prefab` 把相机 `collisionLayers` 覆盖为 `0`，避让实际关闭，`collisionRadius` 不参与高度限位；脚部平面取碰撞体底面，`CharacterController` 中心 `0.78`、高度 `1.55`，底面在角色根节点上方 `0.005`。
- 验证：以 Unity 2022.3.62f3 的 `DotNetSdkRoslyn\csc.dll` 按 `Assembly-CSharp.rsp` 与 `Core.Camera.PlayModeTests.rsp` 编译到临时目录，退出码均为 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 的相机与移动方向、验证覆盖两节同步；Character 维护计数 `0/5 → 1/5`。

## 2026-12-11：角色预制体拆分为共享骨架与 Prefab Variant

- 新增 `Assets/Core/Prefabs/Characters/CharacterRig.prefab`：根节点保存 `CharacterController`、`CharacterVisual`、`PlayerCharacterController`、`PlayerSpawnPointReceiver`，下挂 `Assets/Core/Prefabs/System/Main Camera.prefab` 与 `Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab` 两个嵌套实例。依据：`Assets/Core/Prefabs/Characters/CharacterRig.prefab:10`、`:135`、`:246`。
- 两份角色 Prefab 改为 `CharacterRig` 的 Prefab Variant，模型层级、根节点 `Animator`、发辫骨骼与 `CharacterController.center` 作为 Variant 覆盖；相机、控制器与出生点接收逻辑不再各存一份。依据：`Assets/Core/Prefabs/Characters/娜娜莉（学园之星）.prefab:18656`、`Assets/Core/Prefabs/Characters/娜娜莉（华丽飞踢）.prefab:17637`。
- `Assets/Tests/Editor/CharacterVisualConfigurationTests.cs` 的资产类型断言改为 Variant，补偿共享骨架存在性检查，并把控制器类型名改为 `Core.Scripts.Character.PlayerCharacterController`。依据：`Assets/Tests/Editor/CharacterVisualConfigurationTests.cs:19`、`:44`。
- 场景侧：`PersistentScene` 的 `LocalCharacter` 实例在资产替换后重新绑定名称、出生位置与 `NetworkCharacterManager` 的单机相机、控制器和监听器数组。
- 验证：两份角色 Prefab 调用 `CharacterVisual.TryValidate(true)` 均返回 `True`；实例化后 Animator、相机、监听器、控制器、出生点接收器与碰撞体齐全，无缺失组件。`CharacterRig` 不含模型，`TryValidate` 报告 Animator 缺失属预期。未运行 EditMode 与 PlayMode 测试。
- 文档同步：`Character_Guide.md` 新增共享骨架说明；`Project_Guide.md` 的角色表现资源、`Project_Overview.md` 的角色表现结构、`Multiplayer_Guide.md` 的装配说明与 `Character`/`Project` Router 同步。
- 维护计数：`0/5 → 1/5`。

## 2026-12-10：镜头高度限位改用玩家碰撞体与脚部平面

- `CameraOrbitState.Advance` 增加高度上限参数：仰视时竖直偏移取反，镜头随俯仰升高，最多到 `maxOffsetY`；`minOffsetY` 在平视与俯视时仍抬高相对偏移。依据：`Assets/Core/Scripts/Camera/CameraOrbitState.cs:40`–`:54`。
- `ThirdPersonCamera` 删除 `minHeightY`，改为读取目标根节点 `Collider.bounds` 的底面与顶面并转成相对焦点的上下限；目标没有碰撞体时不做高度限位。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:90`、`:127`、`:144`、`:216`–`:226`；`Assets/Core/Prefabs/Main Camera.prefab:109`–`:126`。
- 仰视到竖直时镜头停在玩家碰撞体顶部，水平偏移按轨道余弦收拢到头顶正上方，高度上限触发的远近变化由相对偏移平滑承接。
- 测试改为 `CameraRotationMathTests.UpwardPitchRaisesTheEyeAndStopsAtTheColliderTop`、`CameraRotationMathTests.FeetPlaneStillLiftsTheEyeWithoutUpwardPitch` 与 `ThirdPersonCameraBehaviourTests.UpwardLookRaisesCameraToColliderTop`；`RaisedCandidateUsesItsActualCollisionPath` 改用目标上的 `BoxCollider` 底面构造抬高路径。依据：`Assets/Tests/PlayMode/Camera/CameraRotationMathTests.cs:107`、`:123`；`Assets/Tests/PlayMode/Camera/ThirdPersonCameraBehaviourTests.cs:97`、`:118`。
- 验证：以 Unity 2022.3.62f3 的 `DotNetSdkRoslyn\csc.dll` 按 `Assembly-CSharp.rsp` 与 `Core.Camera.PlayModeTests.rsp` 编译到临时目录，退出码均为 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 的相机与移动方向、验证覆盖两节同步；Character 维护计数 `4/5 → 5/5`，达到阈值后对照当前实现复核本域权威文档，计数重置为 `0/5`。

## 2026-12-10：第三人称相机仰视到垂直与直上直下的移动方向

- `CameraOrbitState.Advance` 只在平视与俯视时施加最低高度约束，仰视段不夹取期望偏移的 y，眼睛可以降到焦点下方；落到地表以下的部分由 `CameraCollisionResolver` 沿候选方向裁剪。依据：`Assets/Core/Scripts/Camera/CameraOrbitState.cs:43`–`:50`。
- `ThirdPersonCamera` 的 `minPitch` 默认值改为允许镜头抬头到垂直正上方，相机 Prefab 的序列化值同步；`minPitch`、`maxPitch` 与 `minHeightY` 的 Tooltip 按 Euler X 的实际符号改写。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:42`–`:46`、`:71`–`:74`；`Assets/Core/Prefabs/Main Camera.prefab:116`。
- `CharacterMotor.ResolveMoveDirection` 在镜头 forward 没有水平分量时用水平 right 与世界上方叉乘还原水平朝向，垂直视角下前进与横移仍按 yaw 生效。依据：`Assets/Core/Scripts/Character/Movement/CharacterMotor.cs:161`–`:167`。
- 新增 `CameraRotationMathTests.UpwardPitchReachesVerticalAndDropsTheEyeBelowTheFocus`、`CameraRotationMathTests.MinimumHeightStillLiftsTheEyeWithoutUpwardPitch` 与 `ThirdPersonCameraBehaviourTests.DefaultPitchRangeReachesVerticalUpwardLook`。依据：`Assets/Tests/PlayMode/Camera/CameraRotationMathTests.cs:107`、`:122`；`Assets/Tests/PlayMode/Camera/ThirdPersonCameraBehaviourTests.cs:285`。
- 验证：以 Unity 2022.3.62f3 的 `DotNetSdkRoslyn\csc.dll` 按 `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp` 与 `Core.Camera.PlayModeTests.rsp` 编译到临时目录，退出码均为 `0`，仅保留既有 `AutoStartClient.autoConnectInPlayer` 未使用字段警告。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 的相机与移动方向、验证覆盖两节同步；Character 维护计数 `3/5 → 4/5`。

## 2026-12-10：玩家攻击范围倍率

- `PlayerStatsData` 与只读视图包含 `AttackRangeMultiplier`，`PlayerStatsModel` 的 `MultiplyAttackRange` 乘算当前倍率，`AddAttackRange` 增加当前倍率。`StatsManager` 写入后广播属性事件。依据：`Assets/Core/Scripts/Character/Stats/PlayerStatsModel.cs:31`、`:34`、`:40`。
- `Attack` 按当前倍率调用 `DestroyFromAimWithRangeMultiplier`，实际半径进入本地破坏结果与网络请求。依据：`Assets/Core/Scripts/Gameplay/Interactions/Attack.cs:126`、`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:119`。
- 验证记录为 `Tools/RangeLoot/validation.json`，专项覆盖倍率运算、相邻方块破坏、事件次数与攻击载荷半径。
- 维护计数：`2/5 → 3/5`。

## 2026-12-10：攻击组件迁出 Character 域

- `Attack` 由 `Assets/Core/Scripts/Character/Interactions/` 迁到 `Assets/Core/Scripts/Gameplay/Interactions/`，命名空间改为 `Core.Scripts.Gameplay.Interactions`（`Attack.cs:8`、`:15`）；`Character/Interactions/` 目录与 `.meta` 删除，`GameplayModule` 的 `using` 改指新命名空间（`Assets/Core/Scripts/Character/GameplayModule.cs:2`）。
- `Attack` 的网络桥接对象为 `AttackSync`，网络身份判断仍走 `IsLocalCharacter()`；`AttackNetworkBridge` 的文件与类型不再存在（`Attack.cs:37`、`:92`）。
- 文档同步：`Character_Guide.md` 的准心交互、目录约定与网络脚本分类，`Character/Router.md` 的任务路由与证据路径改指 `Assets/Core/Scripts/Gameplay/Interactions/`。
- 维护计数：`1/5 → 2/5`。

## 2026-12-01：Character 域文档与相机、角色注释按当前实现同步

- `CameraService` 与 `AttackService` 已从代码库删除，职责回到组件：`ThirdPersonCamera` 以私有字段持有 `CharacterInputReader`、`CameraOrbitState`、`CameraCursorController`、`CameraCollisionResolver` 与 `started`、`initialized` 标记，并在 `LateUpdate` 内完成输入读取、朝向纠正、避让与 Transform 写入；`Attack` 以私有字段持有 `CharacterInputReader`、`AttackNetworkBridge` 与 `attackRejected`，在 `OnEnable`、`OnDisable`、`Update`、`OnDestroy` 中完成事件订阅、输入读取、射线提交与表现事件发布。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:84`、`:86`、`:88`、`:90`、`:92`、`:94`、`:146`、`:196`、`:211`；`Assets/Core/Scripts/Character/Interactions/Attack.cs:35`、`:37`、`:39`、`:80`、`:89`、`:114`。
- `ThirdPersonCamera` 的公开成员只剩 `SetTarget`，原先的公开只读属性全部删除，缩放直接写字段 `distance`；`Attack` 删除 `AimSource`、`PlayerRoot`、`DestructionEvent`、`GameStartEvent`、`RetryEvent`，保留 `Bind(Transform, Transform)` 与 `AttackFromCrosshair()`，`Bind` 仅在参数非空时覆盖 `playerRoot` 与 `aimSource`。依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:135`、`:206`；`Assets/Core/Scripts/Character/Interactions/Attack.cs:53`、`:125`。
- `PlayerCharacterController` 位于 `Assets/Core/Scripts/Character/PlayerCharacterController.cs`，命名空间为 `Core.Scripts.Character`；`Control/` 目录与 `.meta` 已删除，`CharacterVisual` 的 using 块不再引用 `Core.Scripts.Character.Control`，`CharacterIdSync`、`CharacterMotionSync` 改用 `Core.Scripts.Character`。依据：`Assets/Core/Scripts/Character/PlayerCharacterController.cs:7`、`:15`；`Assets/Core/Scripts/Character/Presentation/CharacterVisual.cs:1`–`:4`；`Assets/Core/Scripts/Networking/Sync/CharacterIdSync.cs:1`、`CharacterMotionSync.cs:1`。
- 相关测试通过反射读取组件字段 `input`、`network`、`started`、`initialized`、`attackRejected`。依据：`Assets/Tests/Editor/GameplayServiceLifecycleTests.cs:74`、`:75`、`:112`；`Assets/Tests/PlayMode/Camera/GameplayServiceLifecycleBehaviourTests.cs:122`；`Assets/Tests/PlayMode/Camera/ThirdPersonCameraCursorTests.cs:233`、`:239`、`:245`。
- 文档与注释同步：`Character_Guide.md:81`、`:89`、`:91`、`:146`、`:175`、`:182`、`:188`、`:190`、`:192`、`:210`、`:213` 按当前实现改写；`Router.md:18`、`:23`、`:25`、`:44`、`:54`、`:61`、`:68`、`:75`、`:79` 同步任务路由、证据路径与并发资源；控制器与模型导入证据路径改为 `Assets/Materials/Models/Resources/CharacterLocomotion.controller` 与 `Assets/Materials/Models/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`。注释依据：`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:9`、`CameraOrbitState.cs:36`、`:42`、`CameraRotationMath.cs:39`；`Assets/Core/Scripts/Character/Input/CharacterInputReader.cs:6`、`:13`、`:29`、`Movement/States/CharacterMovementStates.cs:42`、`:94`、`:117`、`Movement/States/CharacterMovementStateMachine.cs:9`、`Animation/CharacterAnimator.cs:51`、`:72`。
- 本轮为纯文档与注释维护，不增加维护计数。

## 2026-11-19：出生位置事件化与 GamePlayModule 预制件拆分

- `SceneChanger` 移除序列化的 `player` 引用与 `SetPlayerPostion`，改为在场景加载完成后广播 `Assets/Core/SO/Events/PlayerSpawnEvent.asset`（`PlayerSpawnEventSO`）。玩家预制件上的 `PlayerSpawnPointReceiver` 订阅该事件，停用 `CharacterController` 后写入位置；网络玩家只处理本地拥有者，视觉实例与模块子物体跳过。
- 新增 `Assets/Core/Prefabs/GamePlayModule.prefab`（`Attack` 与 `GameplayModule` 绑定组件）与 `Assets/Core/Prefabs/NetworkGamePlayModule.prefab`（`NetworkBlastManager`、`NetworkAudioPlayer` 与 `NetworkIdentity`）。`Attack` 新增 `aimSource`、`playerRoot` 与 `Bind`，由模块绑定到玩家根与本地输入相机。`Main Camera.prefab` 移除 `Attack`；`NetworkPlayer.prefab` 根节点移除 `NetworkAudioPlayer` 与 `NetworkBlastManager`，改为嵌套 `NetworkGamePlayModule` 并通过 `m_RemovedComponents` 移除其 `NetworkIdentity`。
- 两份完整角色 Prefab 嵌套 `GamePlayModule` 供单机角色使用；网络组装链路停用视觉实例内的模块副本，并通过 `NetworkCharacterManager.gameplayModulePrefab` 只为本地拥有者实例化玩家根上的 `GamePlayModule`；远程角色不装配。`Attack` 与 `AudioPlayerManager` 改为在玩家层级内查找 `NetworkBlastManager`、`NetworkAudioPlayer`。
- 验证：以 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 编译 `Assembly-CSharp` 源集，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；`PersistentScene` 与 `NetworkPlayer`、`GamePlayModule`、两份完整角色 Prefab 的锚点均无重复，新增脚本、资产与嵌套 Prefab 引用均可解析。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 的准心交互与高度物理两节同步；`Multiplayer_Guide.md`、`Sync_Protocol.md` 与 `Project_Guide.md` 的组件清单同步。Character 维护计数 `3/5 → 4/5`；Multiplayer 维护计数 `2/5 → 3/5`。

## 2026-11-19：死亡界面改为独立的 GameOver 占位画布组

- 新增 `Assets/Core/Scripts/UI/GameOverCanvas.cs`：常驻场景中的死亡画布组，`Show` 打开画布、释放光标并暂停游戏，`Hide` 收起并恢复时间；订阅 `SceneLoadedEventSO`，场景重载完成后自动收起。
- `PersistentScene` 新增 `GameOverCanvas` 根画布，由 `CanvasGroup`、占位背景图、`GAME OVER` 文本与 `RETRY` 按钮组成。占位视觉使用内置 UI Sprite 与 TMP 默认字体，不引用美术资源；`RETRY` 按钮挂 `RetryButton` 并复用现有 `RetryRequestEvent`。
- `PlayerDamageController` 不再访问 `UIManager`，改为序列化 `GameOverCanvas` 引用；引用留空时死亡只暂停游戏。工程未挂接画布框架时，`UIManager.RequiredInstance` 会抛 `InvalidOperationException`，该调用点已移除。
- 验证：以 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 编译 `Assembly-CSharp` 源集，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；`Library/ScriptAssemblies/Assembly-CSharp.dll` 包含 `GameOverCanvas` 类型与 `gameOverCanvas` 字段。`PersistentScene` 共 131 个锚点无重复，新增脚本、资产与场景引用均可解析。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 玩家数值与生命值一节同步死亡画布方案；Character 维护计数 `2/5 → 3/5`。

## 2026-11-19：移植玩家生命值与数值系统

- 新增 `Assets/Core/Scripts/Character/Stats/`：`PlayerStatsData`、`IPlayerStatsReadOnly`、`PlayerStatsModel`、`StatsManager`、`PlayerDamageController`、`HealthController`、`HealthView`。`StatsManager` 挂在常驻场景的 `PlayerStatsManager` 上，持有本机玩家的运行时模型；`PlayerDamageController` 订阅受击广播扣血，生命归零时请求 GameOver 画布，重试请求先回满血。
- 新增 `Assets/Core/SO/Stats/PlayerStats.asset`（`PlayerStatsSO`）与 `Assets/Core/SO/Events/PlayerDamagedEvent.asset`（`PlayerDamagedEventSO`）。前者保存生命值、伤害与速度的初始值，后者是伤害源广播通道。
- `PersistentScene` 的 `PlayerStatsManager` 挂载 `StatsManager` 与 `PlayerDamageController`；HUD 画布新增 `HealthText`，由 `HealthView` 显示 `HP:当前/上限`。
- 移植范围保留生命值、伤害与速度三项数值及其事件；经验、等级、技能点、击退眩晕、存档接入与属性面板 UI 不在本次范围。联机口径为每个客户端各自维护本机玩家数值，不做跨端同步。
- 验证：Unity 2022.3.62f3 编辑器重新编译 `Assembly-CSharp`，`Library/ScriptAssemblies/Assembly-CSharp.dll`（16:50:15）包含全部新增类型；`Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp`（16:50:14）列出全部新增源文件。`PersistentScene` 内新增脚本与资产引用均可解析，新增 `.asset` 与 `.meta` 成对存在。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 新增「玩家数值与生命值」一节；Character 维护计数 `1/5 → 2/5`。

## 2026-11-17：CharacterMovementSettings 序列化字段补充 Tooltip

- `CharacterMovementSettings` 的 11 个 `[SerializeField]` 字段各补充一条 `[Tooltip]`，写明单位、取值约束与生效条件。字段名、默认值与 `Min`、`Range` 校验保持原样，Inspector 中的配置方式不变。
- 验证：`Assembly-CSharp` 以 Unity 2022.3.62f3 的 Roslyn 与 `Library/Bee/artifacts/1900b0aP.dag/Assembly-CSharp.rsp` 编译，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 描述机制与字段约束，与本次改动不冲突，结论为 `reviewed-no-change`。改动只影响 Inspector 提示，不改变业务实现，不增加维护计数。

## 2026-11-16：破坏结算改用命中方块中心并同步真实命中点

- `AttackResult` 新增 `BlockCenter` 与 `PlatformLocalBlockCenter`：`ExplosionCenter` 保持为射线真实命中点，`BlockCenter` 是命中方块的世界中心，两者各带一份平台局部位置随结果返回。
- `VoxelPlatformDestruction.ExplodeFromRay` 以命中方块中心作为 `BreakBlocksAroundWorldCenter` 的圆心，真实命中点单独保留给表现；`ExplodeAt` 按传入的平台局部爆炸中心结算，并把该位置同时作为两类中心返回。
- `AttackRequestPack` 新增 `PlatformLocalBlockCenter`；`Attack` 同时提交真实命中点与命中方块中心，`NetworkBlastManager` 在远端用命中方块中心复算破坏。
- 依据：命中日志 `命中点=(14.51, -10.00, -0.01)`、`破坏=0`；平台世界变换 `(5, -10, 0)`，方块为 1 单位 Cube，最近方块中心水平距离 0.4901 与 0.5101，均大于 `blastRadius` 0.45。
- 验证：`Assembly-CSharp` 以 Unity 2022.3.62f3 的 Roslyn 与 `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp` 编译，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Character_Guide.md` 准心交互同步两个中心与请求字段。Character 维护计数 `0/5 → 1/5`。

## 2026-11-16：攻击射线临时诊断用于定位，定位后移除

- 定位阶段给 `Attack` 加了编辑器专用开关 `drawAttackRay` 与 `AttackRayDebug`：在 Scene 视图绘制射线、最近物理命中点、玩家自身碰撞箱、平台命中点与爆炸半径圈，Console 输出射线参数、原始命中清单、平台解析结论与破坏数量；攻击输入被拒绝状态或未锁定光标拦下时输出拦下原因。
- 诊断脚手架在问题定位结束后移除，`AttackRayDebug`、`drawAttackRay` 开关与拦下原因日志均不在仓库中保留。
- 验证：诊断接入期间与移除后都用 Unity 2022.3.62f3 的 Roslyn 编译 `Assembly-CSharp`，退出码均为 `0`，仅保留既有 `AutoStartClient` 未使用字段警告。
- 文档与计数：仅临时诊断，不改变业务实现，不增加维护计数。

## 2026-11-16：角色与音频组件的必填引用改为断言

- `Attack` 的 `blastEventSO`、`gameStartEventSO`、`retryEventSO` 改为 `Debug.Assert`，爆炸结算改用 `VoxelPlatformDestruction.RequiredInstance`。
- `AudioTriggerManager.feedbackEvent` 改为断言；单机模式解析玩家改用 `NetworkCharacterManager.RequiredInstance`，联机模式玩家尚未生成时保留可空返回。
- 验证：`Assembly-CSharp` 以 Unity 2022.3.62f3 的 Roslyn 编译，退出码 `0`；`Main Camera.prefab` 的 `Attack` 三个事件引用与 `PersistentScene` 的 `AudioTriggerManager.feedbackEvent` 引用均非空。未运行 EditMode 与 PlayMode 测试。
- 文档与计数：复核 `Character_Guide.md` 的角色链路与准心攻击章节，校验写法与行为描述不冲突，结论为 `reviewed-no-change`。Character 维护计数 `4/5 → 5/5`，达到阈值后重置为 `0/5`。

## 2026-10-28：攻击请求改用平台局部位置与平台 ID

- `Attack` 在爆炸中心有效且平台 ID 为正时发布请求，请求携带平台局部位置、世界水平半径与平台 ID。
- 本地表现事件与网络请求共用 `AttackRequestPack`；Character 维护计数：`3/5 → 4/5`。

## 2026-10-27：攻击网络请求直调与爆炸表现事件

- `Attack` 以 `NetworkClient.localPlayer` 为键缓存本地网络玩家对象上的 `NetworkBlastManager`，本地爆炸结算成功后在该组件上直接调用 `CommandAttack`，并在攻击回路末尾发布 `BlastEventSO`。
- `BlastMessage` 携带 `AttackType`、世界位置和水平半径，表现订阅者据此触发粒子与音效；Character 维护计数：`1/5 → 2/5`。


## 2026-10-20：开局事件接入准心攻击

- 事件资产：`Assets/Core/SO/Events/GameStartEventSO.asset` 为 `VoidEventSO` 类型，与 `FeedbackEventSO.asset` 同目录。
- 订阅：`Attack` 增加 `gameStartEventSO` 字段，`OnEnable` 订阅 `VoidEvent`，`OnDisable` 解除订阅后照旧释放输入资源。
- 拒绝：事件回调按 `rejectAttackOnGameStart` 开关置位内部拒绝标志，标志置位期间 `Update` 直接返回，不读 `AttackPressed` 也不发射线；事件不带载荷，是否拒绝由接受方决定。
- 接线：`Assets/Core/Prefabs/Main Camera.prefab` 的 `Attack` 指向该资产，两份完整角色 Prefab 经嵌套实例继承。
- 验证：Unity 2022.3.62f3c1 编译 0 错误，强制刷新后控制台无工程错误与警告；`Main Camera.prefab` 与 `VoxelArena.unity` 中的该字段均解析到 `Assets/Core/SO/Events/GameStartEventSO.asset`。
- 维护计数：`4/5 → 5/5`。达到 5/5 后复核 Character 域文档，核对输入、运动状态机、动画配置、相机参数、攻击链路与测试程序集的路径和标识符，结论为 `reviewed-no-change`，计数重置为 `0/5`。

## 2026-10-19：修复碎块层索引在静态初始化中调用 Unity API

- 现象：`UnityException: NameToLayer is not allowed to be called from a MonoBehaviour constructor (or instance field initializer)`，栈指向 `Attack..cctor`，随后抛出 `TypeInitializationException`，相机上的 `Attack` 不可用。
- 根因：层索引写在 `MonoBehaviour` 的静态字段初始化里。静态构造在反序列化期间执行，该阶段禁止调用 Unity API，`LayerMask.NameToLayer` 因此抛异常；`VoxelPlatformFragments` 的同类静态字段同样把 Unity 调用放在类初始化中。
- 修复：`VoxelPlatformRenderer` 的静态构造只写入 `-1`，`DebrisLayer` 与 `DebrisMask` 改为首次访问时解析的属性；`Attack` 与 `VoxelPlatformFragments` 直接读取该属性，不再各自持有静态字段。
- 验证：`Assets/Core/Scripts/Environment/` 与 `Attack.cs` 按 Unity 2022.3.62f3c1 的模块与 `Library/ScriptAssemblies/Assembly-CSharp.dll` 重新编译，0 错误；碎块层索引只在 `DebrisLayer` 首次访问时调用 Unity API，`MonoBehaviour` 的静态构造只写入 `-1`。
- 维护计数：`3/5 → 4/5`。

## 2026-10-19：攻击射线排除碎块层

- 命中：`Attack` 在查询掩码里去掉 `VoxelPlatformRenderer.DebrisLayerName` 对应的层，废墟中的碎块不进入命中缓冲，最近命中不会再落在碎块上让攻击静默失败。
- 分配：命中缓冲填满时按 16 → 32 → 64 扩容后重查，`Physics.RaycastAll` 回退分支删除，命中查询不产生托管分配。
- 验证：`Assets/Core/Scripts/Environment/` 与 `Attack.cs` 一同按 Unity 2022.3.62f3c1 的 `UnityEngine`、`UnityEditor` 模块和 `Library/ScriptAssemblies/Assembly-CSharp.dll` 编译通过，0 错误；`UNITY_EDITOR` 定义下的编辑器路径参与同一次编译。
- 维护计数：`2/5 → 3/5`。

## 2026-10-19：抬高镜头观察焦点

- 现象：准心落在角色脚边，前方几米的方块打不到，只能破坏脚下。
- 根因：观察焦点取角色根节点原点，即脚底。最低高度按 `minHeightY` 减去 `targetOffset.y` 计算，焦点在脚底时该下限把镜头的相对偏移顶到 1.5，而镜头旋转仍保持向下的初始俯角。两者叠加后，约 20° 的俯角从离地 1.5 的位置向前射出，落地点只在角色前方约 0.3 米。
- 修复：`Main Camera.prefab` 的 `targetOffset` 抬到胸口高度。焦点上移 1.5，同一俯角下镜头的世界高度随之提高 1.5，落地点从前方约 0.3 米移到约 4.1 米；相对偏移下限降到与焦点同高，平视与仰视时的镜头位置保持不变。
- 验证：`targetOffset` 与 `minHeightY` 只在相机 Prefab 上序列化，两份完整角色 Prefab 与场景均无覆盖。落地点按 `minHeightY`、`targetOffset.y`、`distance` 与初始俯角 20.164° 直接计算。
- 维护计数：`1/5 → 2/5`。

## 2026-10-19：新增准心攻击交互

- 实现：`Assets/Core/Scripts/Character/Interactions/Attack.cs` 从 `CharacterInputReader` 读取 `AttackPressed`，仅在光标锁定时发射射线。起点取相机位置、方向取相机朝向，检测距离按角色根节点到相机的距离加上 `reachDistance` 计算，相机在角色身后的那段不占用攻击范围。
- 命中处理：排除 `Transform.root` 之下的碰撞体，在 `Physics.RaycastNonAlloc` 的未排序结果中取最近的非自身命中，再经 `GetComponentInParent<VoxelPlatformRenderer>` 取得平台并调用 `BreakBlockAtHit`，方块按命中点反查。光标未锁定时左键回落到 UI，按住 `Alt` 或按 `Escape` 期间不触发破坏。
- 挂载：`Attack` 加入 `Assets/Core/Prefabs/Main Camera.prefab`，两份完整角色 Prefab 通过嵌套实例继承，实例上的 `m_RemovedComponents` 为空。
- 验证：`Attack.cs` 以 Unity 2022.3.62f3c1 的 `UnityEngine.CoreModule`、`UnityEngine.PhysicsModule` 与 `Library/ScriptAssemblies/Assembly-CSharp.dll` 编译，0 错误 0 警告。相机 Prefab 的 6 个组件引用与 7 个文档锚点一一对应，`Attack` 的 GUID 与脚本 meta 一致。
- 边界：平台组件是普通 `MonoBehaviour`，破坏结果只作用于调用侧实例。
- 文档与计数：`Character_Guide.md` 新增准心交互一节并同步目录约定，本域 `Router.md` 增加任务路由行。Character 维护计数 `0/5 → 1/5`。

## 2026-10-13：角色动画配置迁移到编辑器资产

- 共用逻辑为 `Assets/Core/Models/Resources/CharacterLocomotion.controller`，Grounded 的 Direct 混合树组合 Idle、Run、Sprint，Run 与 Sprint 使用十方向混合，`Grounded` 参数控制 Jump 的进入与退出。
- 两个角色分别配置 `Assets/Core/Animations/Characters/` 中的 `AnimatorOverrideController`，每份覆盖 22 个槽位。同一角色的 Local、Sync 和模型目录 Prefab 共用覆盖资产，六个 Animator 的 Root Motion 均关闭。
- `CharacterAnimator` 负责读取 `CharacterMotion`、初始化、写参数和落地首帧重置。`PlayerCharacterController` 重绑模型时使用模型已配置的 Animator，复制骨骼跟随与相机参考，沿用根对象运动驱动。
- 验证：`Core.EditorTests` 34/34，`Core.Networking.PlayModeTests` 12/12。六个 Prefab 的 132 个槽位引用与迁移基线逐项一致，待机、跑步、疾跑、跳跃、落地共 30 项实际播放检查通过。证据见 `Logs/AnimatorEditorConfig/Baseline.json` 与 `Verification.json`。
- Character、Project 两域 Guide 与 Router 同步配置入口和资产引用，Character 维护计数为 `3/5`。

## 2026-10-11：修复空中重播跳跃动画

- 现象：正常跳跃后角色在空中重播一次跳跃动画。
- 根因：`AirborneStateNode` 把 `WithinAirborneTolerance` 与 `GroundedAfterMove` 并列为接地判据；`CharacterMotor` 在起跳当帧清零离地计时，整个容忍窗口内该标志都为 true，空中状态因此在窗口内被判回地面，窗口结束后重新进入空中。
- 修复：`AirborneStateNode` 只按 `GroundedAfterMove` 判定接地，离地容忍窗口仅在地面子树内抑制下坡与台阶的悬空帧。
- 测试：新增 `AirborneStatesIgnoreAirborneToleranceWindow`，用七参数上下文覆盖此前恒为 false 的分支；该测试在缺陷实现下以 `Expected: "Rising" But was: "Idle"` 失败。`Core.EditorTests` 28 个测试全部通过。
- 文档：`Character_Guide.md` 补充离地容忍窗口的适用范围。

## 2026-10-11：状态机四项加固（丢弃日志、快照拆分、边沿收敛、时长支持）

- ① 服务端丢弃加日志：`NetworkCharacterMovementSync` 对越界快照按失败项区分原因输出 `Debug.LogWarning`，状态编号超上限、方向长度越界、权重越界分别可辨，并按 1 秒间隔限流。
- ② 拆分 `CharacterMotion`：新增 `Animation/CharacterMotionSnapshot.cs`，只承载能够跨客户端复现的三个字段，成为网络传输的唯一格式。`PlayerCharacterController.ReceiveRemoteMotion` 改为接收快照，再经 `CharacterMotion(CharacterMotionSnapshot)` 构造表现快照。
- ③ 收敛边沿检测：状态机的 `PreviousStateId` / `ChangedThisFrame` 与 `CharacterAnimator.wasGrounded` 并非同一语义，前者只有跑状态机的本地拥有者才有，后者在本地与远程都成立。状态机侧两个属性及其测试已删除，动画层自算方案保留。
- ④ 上下文加时间：`CharacterMovementStateContext` 增加 `DeltaTime` 与 `TimeInState`；`TimeInState` 由状态机维护，同一状态累加、发生转换归零，`CharacterMotor` 每帧回填。语义为进入当前状态后截至上一帧结束的时长，时长阈值类规则晚一帧触发。
- 验证：Unity Console 0 错误 0 警告；`Core.EditorTests` 27 个测试全部通过。
- 文档与计数：`Character_Guide.md` 的对外接口与快照边界说明已同步。Character 维护计数 `0/5 → 1/5`。

## 2026-10-11：角色运动状态机分层化并新增通用分层状态机框架

- 需求：用户要求按上一轮调研结论执行 A+B 两档改造（层级化重写 + 启用同步状态钩子），把相关文件放到正确目录，并清理拉取的教程代码。
- 新框架：`Assets/Core/Scripts/StateMachine/`，程序集 `Core.FrameWork.StateMachine`（纯 C#、不依赖 `UnityEngine`、`autoReferenced`）。`HierarchicalState<TContext>` 提供 `InitialChild`、`ResolveTransition`、`OnEnter`、`OnExit`、`OnUpdate`；`HierarchicalStateMachine<TContext>` 每帧沿活动路径自上而下解析目标，按最近公共祖先切换：退出旧分支自下而上、进入新分支自上而下，全部在当帧完成。
- 框架的两处设计约束：转换起点取**当前叶子**而非发起转换的状态，父状态发起的转换因此会正确退出其活动子状态；退出时先与父状态断开再回调，避免父状态沿活动路径重复退出同一子状态。
- 角色改造：状态树改为「根 → 地面/空中 → 叶子」。`Idle`、`Run`、`Sprint` 归入地面子树，`Rising`、`Falling` 归入空中子树；根承担起跳，地面父状态承担非跳跃离地与三态解析，空中父状态承担接地与速度换向。原先 `Idle`、`Run`、`Sprint` 三个状态类逐字重复的起跳与离地判定、`Rising` 与 `Falling` 镜像的速度换向判定，均上提到父状态。
- 协议零影响：三个父状态不进入 `CharacterMovementStateId`，五个同步值仍是 `Idle=0`、`Run=1`、`Sprint=2`、`Rising=3`、`Falling=4`；`CharacterMotor`、`CharacterMotion`、`NetworkCharacterMovementSync` 与 `Sync_Protocol.md` 均未改动。
- B 档钩子：状态机新增 `PreviousStateId` 与 `ChangedThisFrame`，把本帧是否转换、从哪个状态转来统一提供给表现层做边沿检测，替代各消费方自行维护上一帧状态。角色状态未在钩子上挂业务副作用：运动归 `CharacterMotor`、表现归 `CharacterAnimator`，落地首帧重置权重在 `CharacterAnimator.Apply` 内按 `wasGrounded` 边沿执行。
- 验证：Unity Console 0 错误 0 警告；`Core.EditorTests` 27 个测试全部通过。`HierarchicalStateMachineTests` 覆盖启动下钻顺序、子树内兄弟切换不退出公共祖先、父状态发起转换时退出活动子状态、同帧完成转换、目标等于当前叶子时不重复触发钩子、回到祖先时重建默认分支；`CharacterMovementStateMachineTests` 覆盖状态边沿信息与同步编号冻结。
- 文档与计数：`Character_Guide.md` 的角色链路、运动状态与动画、目录约定、验证覆盖、维护触发已同步，本域 `Router.md` 与 `../Project/Project_Guide.md` 同步新增程序集与程序集定义文件不可引用预定义程序集 `Assembly-CSharp` 这一约束。Character 维护计数 `4/5 → 5/5`，达到阈值后复核本域权威文档并重置为 `0/5`。框架目录新增 `README.md`，汇总新增状态的写法、新数据接线与联网需同步改动的 5 处。

## 2026-10-11：收紧学园之星裙摆并补齐大腿碰撞

- Local、Sync 两套学园之星 Prefab 的 8 条裙链 DynamicBone 起点为 `_002`，上段保持动画姿势，只模拟下缘；后裙组件不再重复处理独立尾部链，尾部组件保持原配置。
- 参数：阻尼 `0.75`、弹性 `0.8`、刚度 `0.94`、平移跟随 `0.8`、粒子半径 `0.006 m`，前四项分布曲线均为 `1`。插件实际参数为主值与曲线的乘积。
- 碰撞：每套两个大腿胶囊，Outside、X 轴、中心 `(-0.18217, 0, 0)`、半径 `0.065 m`、高度 `0.36 m`；裙链引用骨盆和两侧大腿。胶囊按腿部网格中段半径中位数 `0.0626 m` 校准。每套 28 个 DynamicBone、8 个 Collider。
- 验证：两套 Prefab 各覆盖 22 个实际动画，每片段 180 帧，叠加平移、急停和 90° 转向。上段物理偏转 `146.92868° -> 0°`，下缘最大偏移 `0.2597848 -> 0.0733006 m`，待机最大约 `0.0069702 m`。胶囊代理穿透采样数 `6358 -> 1479`，阈值 `1 mm`；最大代理穿透 `0.0707656 -> 0.0375702 m`。常驻场景实例已继承新参数。Unity Console 为 0 错误、0 警告。
- 技术边界：动态骨骼的碰撞后骨长约束会重新引入穿透，骨端检测不覆盖裙面，大幅抬腿存在局部穿模。固定上段与所有姿势避让存在约束冲突。维护计数保持 `4/5`。
- 证据：`Logs/SkirtFix_20261011/Preview.cs`、`preview-results.json`、`saved-results.json` 与 `*-before.png`、`*-after.png`、`*-saved.png`。Character、Project 两域 Guide 与 Router 已同步。

## 2026-10-11：修复华丽飞踢运行时嘴部下移

- 根因：FBX 自动 Humanoid 映射将脸部控制根 `mouth` 映射为 `Jaw`。该骨骼下挂嘴唇、嘴角和牙齿控制骨骼，实际待机片段 `Idle_Wait_A` 使其局部旋转偏离初始姿势 `10.28555°`，通过蒙皮造成嘴部下移。
- 因果对照：同一动画姿势下先 `BakeMesh`，再仅恢复 `mouth.localRotation` 后重新烘焙。原 Avatar 的 1122 个脸部顶点受影响，最大位移 `0.01277462 m`，最大向下位移 `0.0118413 m`。临时 Avatar 仅移除 Jaw 映射后，嘴部旋转、受影响顶点数与顶点差均为零，导入映射确认为原因。
- 正式修复：通过 `ModelImporter` 更新 `Assets/Core/Models/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`，移除 Jaw 映射，人形映射 54 项，显式保存 351 项骨架描述，`autoGenerateAvatarMappingIfUnspecified` 关闭。导入后的 `Avatar.isValid`、`Avatar.isHuman` 均为真，Jaw 映射数为零。模型 GUID 保持 `f75e3b29cf8cbb4458c41c2184aeb2da`，Local、Sync Prefab 的 Avatar 引用保持 `fileID: 9000000`。
- 动画验证：两套 Prefab 各核验全部 22 个配置片段、88 个采样点，合计 176 个。最大嘴部旋转与嘴部引起的蒙皮差均为零，播放片段不匹配为零；左大腿动画旋转达到 `105.3603°`，身体动画正常求值。
- 实际初始化链路：按两套 Prefab 的配置分别调用项目 `CharacterAnimator.Initialize`，各以 `1/60` 秒推进 Animator 120 帧，实际播放片段均为 `Idle_Wait_A`，最大嘴部旋转均为零。Unity Console 为 0 错误、0 警告。过程证据见 `Logs/MouthAnimationFix_20261011.md`。
- 文档与计数：Character、Project 两域 Guide、Router 与置顶开发记录已同步。Character 维护计数 `3/5 -> 4/5`。

## 2026-10-11：脸部与眼睛类材质开启 _IsFace

- 改动：13 个材质的 `_IsFace` 全部为 `1`。磁盘与 AssetDatabase 两侧一致。
- 判定依据（`NiloToonLightingEquation.hlsl` 的 `ShadeSingleLight`）：`_IsFace = 0` 时 `litOrShadowArea` 取 `smoothstep(_CelShadeMidPoint - _CelShadeSoftness, _CelShadeMidPoint + _CelShadeSoftness, NoL)`，即标准 NdotL 硬交界线；`_IsFace = 1` 时改为 `lerp(0.5, 1, litOrShadowArea)`，把明暗压缩到 0.5~1 区间，脸部不再出现贴脸的明暗交界。
- 归属判定：`MI_player_010_gaoguang` 是脸部高光/光泽叠加层，`_Mode: 2`、`_SrcBlend: 5`、`_DstBlend: 10`、队列 3000，透明度与脸部一致才对齐，一并纳入；`MI_player_010_eyelash` 属面部几何，同样按脸部处理。身体与头发材质 `MI_player_010_nanally_fashion3_1/2`、`MI_player_010_nanally_fashion2_*`、各 `*_hair_*` 保持 `0`，走正常 NdotL 交界线。
- 效果实测：同一场景、同一相机位、同一次执行内对照 `_IsFace = 0` 与 `_IsFace = 1`，320×320 脸部特写。受影响 3558 像素，其中 3546 变亮、12 变暗，最大提亮 0.357，呈单向提亮。全图平均亮度 0.3540 → 0.3553，脸部占画面约 3.5%。对照图见 `Logs/ToonMigration/face_isfaces0.png` 与 `face_isfaces1.png`。
- 测量约束：材质改动后的跨调用独立测量受编辑器状态影响，`editor_state` 的 `is_stale` 为 true 时 AssetDatabase 未重读材质，测量结果不可靠。对照测量在同一次执行内完成，或先确认 `is_stale` 为 false。
- 参数现状：`_OutlineZOffset` 为默认 `0.0001`，着色器里 `0.03 * _IsFace` 的脸部固化补偿独立于该参数，脸部边缘出现多余描边时再调。维护计数保持 `3/5`。

## 2026-10-11：新增角色轮廓光并挂到 4 个角色 Prefab

- 新资产：`Assets/Core/Prefabs/Lights/CharacterRimLight.prefab`。Point Light，颜色 `(1, 0.96, 0.90)`，强度 `2.2`，范围 `4.5`，`shadows = None`，`renderMode = ForcePixel`，`lightmapBakeType = Realtime`，本地位置 `(0, 1.35, -0.75)`。
- 强度取 2.2：ToonLit 的额外光通道在 `NiloToonLightingEquation.hlsl` 里按 `0.25` 缩放，`isAdditionalLight ? 0.25 : _DirectLightMultiplier`，与主方向光不是同一条通路。
- 应用方式：作为嵌套 Prefab 实例加到 4 个角色 Prefab 根节点下，`CharactersForLocal` 两个、`CharactersForSync` 两个。实例上的位置/旋转/缩放覆盖清理后统一继承源 Prefab，改光源 Prefab 对 4 个角色同时生效。
- 光位方向约定：角色中心约 `(0, 0.8, 0)`，`Main Camera` 在角色本地 `(0, 2, -2.5)`，相机位于角色的 -Z 侧，远离相机的角色背后是更负的 Z。实测光相对角色中心偏移约 `(0, 0.57, -0.63)`，落在 4.5 范围内。
- 光位证据：相机离屏渲染逐像素对照两种光位，320×320，角色约占 88×122 像素。相机侧 `z=+0.55` 受影响 5019 像素、最大 Δ 0.344、平均 Δ 0.00584；角色背后 `z=-0.75` 受影响 5141 像素、最大 Δ 0.291、平均 Δ 0.00752。背后光位平均变化强 29%、峰值更温和，符合轮廓光照亮边缘的特征，故取 `z=-0.75`。
- 顺带核实：38 个项目自有材质全部转换成功，角色 23、草地 9、树与枝 6，插件 116 个未动。`LocalCharacter` 的 12 个 `SkinnedMeshRenderer` 全部使用 ToonLit。属性核对通过，含 `eye_touming` 的 `_BaseMap_ST` 保持 `scale(0.5, 1)`、`_Src/_DstBlend` 为 `5/10`、队列 3000，`pine` 与 `bark` 的 `_BaseMap` 偏移保持 `(0, -1)`。
- 维护计数保持 `3/5`。

## 2026-10-11：角色材质切换到三渲二着色器

- 范围：两套娜娜莉模型共 23 个角色材质使用 `My_3DProject/Toon/ToonLit (NiloCat URP)`。
- 材质事实：23 个角色材质中 21 个为不透明，`eye_bantou` 与 `eye_touming` 为半透明，`_Mode: 2`、`_SrcBlend: 5`、`_DstBlend: 10`、`_ZWrite: 0`、渲染队列 3000。全部 23 个都声明 `_Cutoff = 0.5`，按 alpha 裁切处理。
- `eye_touming.mat` 的 `_MainTex` 缩放为 `x = 0.5`，双眼高光共用半张贴图。该 Scale 写入新材质的 `_BaseMap_ST`，手工调整材质时不要重置。

## 2026-10-10：修正远程动画注释中的失效组件引用

- `PlayerCharacterController` 的 `LateUpdate` 注释改为如实描述当前直接使用 Idle 回退，`ApplyRemoteAnimation` 内的「首个快照尚未到达」改为「运动状态尚未接入」。
- 只改注释：`IsRemoteNetworkPlayer` 判定、`ApplyRemoteAnimation` 的 Idle 回退行为、`CharacterMotor` 与状态机代码均未动。
- 维护计数保持 `3/5`。

## 2026-10-10：修复第三人称相机避让的 y 轴高频抖动

- 根因：`CameraOrbitState.Advance` 在 `Vector3.SmoothDamp` 之后对候选向量夹取最低高度，而该候选向量同时是避让 `SphereCast` 的检测路径。夹取 y 使路径变陡、越过矮障碍后不裁剪，镜头升到最低高度；下一帧从高位出发、路径恢复水平又撞上障碍，镜头掉回裁剪位置并清空平滑速度，形成逐帧极限环。
- 修改：删除平滑结果的二次高度夹取，最低高度只由期望偏移保证，平滑只负责收敛并允许过渡期短暂低于它。`distance`、`minDistance`、`minHeightY` 语义、`0.01m` 接触余量、命中数组扩容与受阻清速逻辑均未改动。
- 证据：离线数值复刻 `Vector3.SmoothDamp` 公式与膨胀包围盒 slab 相交检测。静态矮墙、高 `0.75~1.25`、`z=-1.5`、`smoothSpeed=10`、低俯角下，改前相邻帧 y 差稳定为 `±0.34m` 且每帧交替，改后恒为 `0`；无限高墙下改前 `f0→f1` 单帧跳 `0.92m`，改后恒定不变。
- 维护计数保持 `3/5`。

## 2026-10-10：角色功能目录与五态代码边界文档同步

- 角色目录为 `Control/`、`Input/`、`Movement/States/`、`Animation/`、`Presentation/`；运动参数归 `Movement/`，动画配置归 `Animation/`。状态基础结构和五个独立状态类集中为两个文件，原 Networking 脚本保持原目录。
- `CharacterMotor`、状态机、`CharacterMotion` 与根控制器的实际实现已同步进 Guide。
- 主编辑器 EditMode `Core.EditorTests` 10/10 通过，无失败或跳过；11 个迁移脚本 GUID 与 `HEAD` 对照一致。
- 维护计数保持 `3/5`。

## 2026-10-08：缓存网络身份缺失结果

- `PlayerCharacterController` 新增 `networkIdentityInitialized`，首次身份查询即标记完成，单机角色不再每帧查询不存在的 `NetworkIdentity`。
- 回归测试覆盖缺失结果缓存、已有身份及归属变化、延迟挂载 Animator。PlayMode 网络任务成功，完成 12 项、未报告失败；EditMode 8/8；控制台无错误或警告。
- 维护计数 `2/5 -> 3/5`。

## 2026-10-08：单机相机和音频启停改用显式引用

- 新增 `standaloneCameras`、`standaloneCameraControllers`、`standaloneListeners` 场景引用数组，绑定单机角色的 `Main Camera` 组件；单机相机路径的三次全局扫描和父级身份查询已移除。
- 测试覆盖引用有效性、启停恢复和未配置对象隔离。EditMode `Core.EditorTests` 8/8；PlayMode 网络与相机测试任务成功，完成 49 项、未报告失败。
- 维护计数 `1/5 -> 2/5`。

## 2026-10-08：单机角色启停改用场景引用

- `NetworkCharacterManager.standalonePlayer` 直接引用常驻场景单机角色，启停不再扫描角色控制器。
- 测试覆盖场景引用和仅切换指定对象；停用后恢复及角色、相机联合切换均通过。主编辑器 EditMode `Core.EditorTests` 7/7、PlayMode `Core.Networking.PlayModeTests` 9/9，无失败或跳过。
- 维护计数 `0/5 -> 1/5`。

## 2026-10-08：脚本目录按知识域重组，相机脚本独立成域

- 证据：`git status --short` 只出现重命名与新增、没有脚本丢失；Unity Console 0 error；PlayMode `Core.Camera.PlayModeTests` 40/40 与 `Core.Networking.PlayModeTests` 9/9（合计 49/49）、EditMode `Core.EditorTests` 5/5 通过；编辑器内读取三个含相机的 Prefab 均解析出 `ThirdPersonCamera` ×1 且脚本路径为 `Assets/Core/Scripts/Camera/Runtime/ThirdPersonCamera.cs`，角色 Prefab 上 `DynamicBone` 仍为 ×8。
- 结构：`Assets/Core/Scripts/Movement/Runtime/` 的 5 个相机脚本移入 `Assets/Core/Scripts/Camera/Runtime/`；`Movement/` 更名 `Character/`，保留 `Config/`、`Runtime/` 分层，只放输入、运动、动画与外观装配；第三方 `DynamicBone` 的 4 个脚本移入 `Assets/Plugins/DynamicBone/`，与 `Mirror/` 同级，因无 asmdef 编译进 `Assembly-CSharp-firstpass`；测试目录与运行时代码同构，`Tests/PlayMode/Movement/` 更名 `Tests/PlayMode/Camera/` 且程序集更名 `Core.Camera.PlayModeTests`，联机用例归入 `Tests/PlayMode/Networking/`，程序集名不变。
- 所有移动都连同 `.meta` 一起执行，脚本与目录 GUID 不变，三个含相机的 Prefab 与场景引用无需改动。
- 本次为纯目录整理与文档同步，不改变业务实现，维护计数保持 `0/5`；相机职责拆分本身见 `审查并拆分第三人称相机` 条。
- 既有条目里的 `Movement/` 路径保留原文作为当时证据，新旧映射以本条为准。`ThirdPersonCameraRotationTests.cs` 由 `CameraRotationMathTests.cs` 与 `ThirdPersonCameraBehaviourTests.cs` 承担。

## 2026-10-08：审查并拆分第三人称相机

- 证据：相机入口与四个 `Camera*.cs` 辅助类、`ThirdPersonCameraBehaviourTests.cs`、`CameraRotationMathTests.cs`、原光标测试；主编辑器 PlayMode 相机与网络装配 49/49、EditMode 5/5 通过，无失败或跳过；Console 无 error。读取两个本地角色 Prefab 的 `SerializedObject`，17 个字段、脚本 GUID 与朝向参数保持不变。本次未改场景、Prefab 或网络代码。
- 旧实现的问题：角色父节点转向额外带动镜头约 1.74 度，近墙仍留在墙后，抬高后未查真实路径，目标销毁访问失效 Transform，启停后光标未恢复，左键捕获增量进入镜头，未初始化的远程组件停用释放本地光标。
- 拆分：`ThirdPersonCamera` 只保留配置、绑定和生命周期编排；`CameraOrbitState` 缓存独立世界姿态与相对偏移；`CameraCursorController` 管理持有者及切换帧；`CameraCollisionResolver` 检测最终候选路径并处理满缓冲区；`CameraRotationMath` 提供指数系数和连续限速积分。
- 镜头旋转改为指数系数，角色转向精确积分 `min(k*r,v)`，30/60/120 FPS 的固定时长结果一致。
- 避让在高度约束与平滑之后执行，不重复扣球半径或用缩放下限推回墙后；命中裁剪写回偏移并清空速度。覆盖 20/140 个自身碰撞体、半径与层配置、障碍移除恢复。
- 修正 `minDistance`、`maxDistance`、`minHeightY` 与启停光标 Tooltip。输入量纲、网络归属和 Prefab 层级不变。
- 独立只读复审发现外部释放光标后不能重新捕获、检测球起始重叠会阻止向外退出两个边界，已修复。退出重叠仅在包围盒分离平面能证明安全时允许，并对其他墙裁短后的最终偏移再次检查，避免退回未完全脱离的重叠位置。暂停后平滑恢复测试通过。
- `Client_Guide.md` 的角色链路、输入与装配边界已同步。维护计数 `4/5 -> 5/5 -> 0/5`。

## 2026-10-08：去掉朝向纠正死区、修掉收尾瞬移，运行期标记移到 Header

- 证据：`Assets/Core/Scripts/Movement/Runtime/ThirdPersonCamera.cs`、`Assets/Core/Tests/PlayMode/Movement/ThirdPersonCameraRotationTests.cs`、PlayMode `Core.Movement.PlayModeTests` 9/9 通过、EditMode `Core.EditorTests` 5/5 通过、Unity Console 0 error、Prefab 反序列化核对 `targetRotateSmooth=15` 与 `targetRotateSpeed=360`、反射核对 17 个可配置字段全部带 Tooltip 且不再含运行期标记。
- 用户连续反馈两个问题：加死区后镜头移动卡顿；改用纯限速后大角度回正的最后一段仍然瞬移。两者都先用失败用例复现再改：死区实现下 0.5 度角差永远停在 0.5 度，停走交替就是卡顿来源；纯限速实现的收尾由 `Quaternion.RotateTowards` 在剩余角差小于单帧行程时一次转完。
- 最终规则：单帧步长 = `min(remaining * (1 - exp(-targetRotateSmooth * deltaTime)), targetRotateSpeed * deltaTime)`，再交给 `Quaternion.RotateTowards` 写入。指数项按帧长计算、收尾多帧递减且与帧率无关；限速项只限制大角差峰值。`targetRotateSmooth` 默认 15/秒，`targetRotateDeadZone` 已删除。
- 用例：`ThirdPersonCameraRotationTests` 三条，大角差单帧行程受限速约束、小角差持续收敛、收尾存在多帧递减行程。与既有光标用例合计 PlayMode 9/9。
- Tooltip 约定：运行期能否生效写在各分组 Header 上，如「环绕（运行时可改）」，Tooltip 只描述字段作用。
- 维护计数 `3/5 -> 4/5`。

## 2026-10-08：相机朝向纠正改为限速加死区，并为可配置字段补 Tooltip

- 证据：`Assets/Core/Scripts/Movement/Runtime/ThirdPersonCamera.cs`、`Assets/Core/Tests/PlayMode/Movement/ThirdPersonCameraRotationTests.cs`、PlayMode `Core.Movement.PlayModeTests` 8/8 通过、EditMode `Core.EditorTests` 5/5 通过、Unity Console 0 error、Prefab 反序列化核对 `targetRotateDeadZone=1` 与 `targetRotateSpeed=360`、反射核对 17 个可配置字段全部带标记。
- 现象：镜头朝向与角色朝向差异很大时纠正过度。根因是 `target.rotation = Quaternion.Slerp(target.rotation, Euler(0, yaw, 0), Time.deltaTime * targetRotateSmooth)`：角速度正比于剩余角差，180 度时约 2700 度/秒，是 `CharacterMovementSettings.rotationSpeed` 的 7.5 倍且无上限；系数随帧长变化，掉帧到 66.7 毫秒以上时被 Slerp 夹断成一帧贴到目标朝向；接近 180 度时最短路径数值不稳。定位时排除其它写入者：`CharacterMotor.RotateTowards` 因所有 Prefab 的 `orientToMovement: 0` 未生效，`NetworkTransformReliable` 在 owner 与 host 上通过 `!isOwned` 与 `!IsClientWithAuthority` 跳过纠偏。
- 修复：改为 `Quaternion.RotateTowards(target.rotation, Euler(0, yaw, 0), targetRotateSpeed * deltaTime)`，角差进入 `targetRotateDeadZone` 后不再写入；`targetRotateSpeed` 默认 360 度/秒，与 `CharacterMovementSettings.rotationSpeed` 对齐。`targetRotateSmooth` 已删除，Prefab 中残留的序列化行由 Unity 忽略，运行时取代码默认值。
- 用例：新增 `ThirdPersonCameraRotationTests`。实现前 180 度角差单帧纠正 26.12 度、超过限速允许的 10 度；实现后 2/2 通过，与既有光标用例合计 8/8。
- Tooltip：`ThirdPersonCamera` 的 17 个可配置字段全部补 Tooltip，并以【运行时可改】/【运行时不可改】标注播放模式中修改是否生效；`maxDistance`、`lockCursor` 为条件生效，触发条件写在 Tooltip 内。
- 维护计数 `2/5 -> 3/5`。

## 2026-10-08：输入统一到 Input System 并新增 Alt 释放光标

- 证据：`Assets/Core/Input/PlayerControls.inputactions` 与其导入器生成的 `PlayerControls.cs`、`Assets/Core/Scripts/Movement/Runtime/CharacterInputReader.cs`、`Assets/Core/Tests/PlayMode/Movement/ThirdPersonCameraCursorTests.cs`、Unity Console 0 error、PlayMode 6/6 通过、EditMode `Core.EditorTests` 5/5 通过。
- 输入资产 `PlayerControls.inputactions` 的动作表 `Player` 含 `Move`、`Look`、`Zoom`、`Sprint`、`Jump`、`ReleaseCursor`、`FreeCursor`、`LockCursor`；`Move` 用 WASD 与方向键两个 2DVector 复合加手柄左摇杆，包装类由导入器生成。
- `CharacterInputReader` 是唯一输入入口，集中处理量纲换算：`<Mouse>/delta * 0.1` 对应 `Mouse X/Y` 灵敏度 `0.1`，`<Mouse>/scroll/y * 0.1 / 120` 对应 `Mouse ScrollWheel` 每格 `0.1`，按 Windows 标定。
- `ThirdPersonCamera` 与 `PlayerCharacterController` 使用 Input System，输入实例按需创建，`OnDestroy` 中 `Disable` 后 `Dispose`，专用服务器与远程玩家不创建实例。
- 相机新增 Alt 自由光标：按住时强制释放并显示光标、忽略鼠标转动与滚轮缩放、左键不再重新锁定；松开时按进入前的意图恢复，窗口无焦点时不抢回鼠标，锁定状态跳变当帧跳过鼠标增量。
- 自动化用例覆盖初始锁定、Alt 释放、Alt 松开恢复、Alt 之前已释放时保持释放、锁定期间转动 20 度与滚轮 0.2 的量纲、Escape 释放、左键重新捕获、按住 Alt 时左键不抢回光标。
- 维护计数 `1/5 -> 2/5`。

## 2026-09-30：修复单机无相机与联机第三角色

- 联机表现模式以 `NetworkClient.isConnected` 判断，连接尝试和重试期间保留单机相机。
- `PlayerCharacterController` 使用同一条件判断输入归属，未连接时单机角色继续输入、重力和碰撞运动。
- 已连接时禁用 `PersistentScene` 中没有 `NetworkIdentity` 的场景单机角色；双编辑器只显示两个网络角色。
- 单机角色保持场景初始高度，通过 `CharacterController` 重力自然落地。

## 2026-09-30：修复联机角色落地与相机方向

- 修正 `PersistentScene/Managers/NetworkCharacterManager.localCharacterPrefabs[]`，改为引用本地角色 Prefab 根对象，不再引用 Prefab 内部骨骼节点。
- 两个 `NetworkStartPosition` 位于 `TerrainCollider` 上方约 `0.2m`；角色高度由 `CharacterController`、重力和碰撞位移收敛。
- 本地网络角色显式绑定自己的 `Main Camera` 为 `inputSpace`；实测相机偏航 `90°` 后前进方向同步旋转。
- 加法场景加载完成后重新禁用非网络相机，避免后加载玩法场景的相机抢占 `Camera.main`。

## 2026-09-30：模型替换时重绑动画驱动

- `PlayerCharacterController` 提供模型替换后的 `Animator` 重绑定入口。
- `CharacterAnimator` 对已销毁的 Unity `Animator` 增加保护，避免切换模型后的下一帧继续调用失效对象。
- 摄像头和视觉模型保持在本地模型 Prefab 内，单机模型配置由网络根对象接管。

## 2026-09-29：建立客户端模块权威入口

- 依据 `Assets/Core/Scripts/Movement/` 实际代码建立客户端模块。
- 记录输入、运动、动画和相机职责。
- 联机时通过可选 `NetworkIdentity` 限制本地玩家输入，`PlayerCharacterController` 为普通 `MonoBehaviour`。
