# 角色系统

文档 ID：`CHARACTER-GUIDE`
状态：`Active`
最后核验：`2026-12-14`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

### 维护触发

修改 Character 目录、Camera 目录、输入资产、输入系统设置、角色输入、CharacterController、动画数据流、本地相机、朝向参数与 Tooltip 约定、光标规则、分层状态机框架或角色状态树时更新本文档。共用动画 Controller、角色覆盖资产、Prefab 动画绑定、角色 FBX 导入、人形 Avatar 映射或面部骨骼配置变化时，同时维护本文档与 `../Project/Project_Guide.md`；分层状态机框架的程序集边界变化时，同时维护 `../Project/Project_Guide.md` 的工程配置一节。

## 文档内目录

- [角色链路](#角色链路)
- [运动状态与动画](#运动状态与动画)
- [编辑器动画配置](#编辑器动画配置)
- [人形映射与面部骨骼](#人形映射与面部骨骼)
- [相机与移动方向](#相机与移动方向)
- [高度与物理](#高度与物理)
- [输入归属](#输入归属)
- [输入系统与光标规则](#输入系统与光标规则)
- [准心交互](#准心交互)
- [玩家数值与生命值](#玩家数值与生命值)
- [目录约定](#目录约定)
- [验证覆盖](#验证覆盖)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

## 角色链路

```text
CharacterInputReader（PlayerControls.inputactions）
  → PlayerCharacterController
  → CharacterInput
  → CharacterMotor（内部维护 CharacterMovementStateMachine）
  → CharacterMotion
  → CharacterAnimator
  → CharacterBoneFollower
```

- `CharacterInputReader` 是唯一输入入口，按需创建并启用 `PlayerControls`。
- `AudioTriggerManager` 复用 `CharacterInputReader` 读取测试音效输入，并订阅命中通知按攻击类型请求油桶爆炸与岩石碎裂音效；组件停用时释放输入资源。
- `CharacterAudioEmitter` 挂在本地玩法模块上，读取 `PlayerCharacterController.CurrentMotion` 的相邻两帧：进入 `Rising` 时请求起跳音效，`Run`/`Sprint` 期间按间隔请求跑步音效，订阅 `PlayerDamagedEventSO` 请求受伤音效。请求经 `FeedbackEventSO` 交给 `AudioPlayerManager` 的对象池播放，联机时再由本地玩家转发给其他观察者。
- `Attack` 保留序列化引用、公开接口与 Unity 回调，组件自身持有 `CharacterInputReader`、`AttackSync` 与攻击拒绝状态，在回调内完成事件订阅与退订、输入读取、射线提交与表现事件发布。
- `PlayerCharacterController` 读取输入并组织移动和表现更新。
- `CharacterInput` 保存当前帧的移动、疾跑和跳跃输入。
- `CharacterMotor` 根据相机水平朝向计算世界移动方向，处理加减速、重力、跳跃和 `CharacterController.Move`。
- `CharacterMovementStateMachine` 接收 `CharacterMotor` 的运动后反馈，维护五个离散状态；状态树按「根 → 地面/空中 → 叶子」三层组织，`CharacterMotion.State` 记录当前叶子状态。
- `CharacterMotion` 保存动画层使用的移动状态。
- `CharacterAnimator` 读取 `CharacterMotion`，驱动已配置 Animator 的参数并处理落地首帧。
- `CharacterBoneFollower` 使用视觉 Prefab 中保存的初始姿势偏移，在动画更新后执行骨骼跟随。
- `ThirdPersonCamera` 保留序列化配置、`SetTarget` 和 Unity 回调，组件自身持有 `CharacterInputReader`、`CameraOrbitState`、`CameraCursorController`、`CameraCollisionResolver` 以及 `started`、`initialized` 标记，在回调内完成输入读取、角色朝向纠正、避让与相机 Transform 写入。静态类 `CameraRotationMath` 提供指数系数与有界角度步进计算。

`Attack` 与 `ThirdPersonCamera` 的输入读取器、拒绝状态、轨道与光标状态都由组件实例持有。输入读取器按需创建 `PlayerControls`，组件停用时释放，重新启用后再次按需创建；攻击拒绝状态与相机 `started` 标记随组件实例保留，相机 `initialized` 标记在停用、目标失效或暂停时清除。销毁时组件释放输入资源。

## 运动状态与动画

- `Movement/States/CharacterMovementStateMachine.cs` 集中定义状态枚举、反馈上下文、层级节点基类和状态机；`CharacterMovementStates.cs` 集中定义根、地面、空中三个父状态与五个叶子状态。状态转换统一经过 `Exit`、按最近公共祖先切换和 `Enter`。
- 状态树为「根 → 地面/空中 → 叶子」三层：`Idle`、`Run`、`Sprint` 是地面子树的叶子，`Rising`、`Falling` 是空中子树的叶子。三个父状态只参与转换解析，不进入 `CharacterMovementStateId`，五个同步数值为 `Idle=0`、`Run=1`、`Sprint=2`、`Rising=3`、`Falling=4`，网络线格式只包含这五个数值。
- 转换规则按子树的共有部分上提。根状态承担起跳，起跳当帧清零离地计时，先于地面子树判定，向上速度因此不会在贴地判定中被当作 `Run` 或 `Idle`。地面父状态承担非跳跃离地与 `Idle`、`Run`、`Sprint` 三态解析。空中父状态承担接地与按竖直速度方向解析 `Rising`、`Falling`。非跳跃的短暂离地在 `CharacterMovementSettings.airborneTolerance` 窗口内仍按地面状态解析，超出窗口后进入空中子树，下坡与台阶造成的悬空帧因此不会误播跳跃动画。离地容忍窗口只在地面子树内生效，空中子树按移动后是否真实接地判定，主动起跳后窗口内保持空中状态。
- 转换以当前叶子为起点、按最近公共祖先执行：退出旧分支自下而上、进入新分支自上而下，全部在当帧同步完成，不占用额外帧；同一子树内的兄弟切换不会退出公共祖先。
- 分层状态机框架位于 `Assets/Core/Scripts/Character/StateMachine/`（程序集 `Core.FrameWork.StateMachine`，纯 C#、不依赖 `UnityEngine`），提供同步的 `OnEnter`、`OnExit`、`OnUpdate` 钩子，不使用异步任务。角色状态不在钩子上挂业务副作用：运动由 `CharacterMotor` 承担，表现由 `CharacterAnimator` 承担。
- 状态机对外暴露 `CurrentStateId` 与 `TimeInState`。`TimeInState` 是进入当前状态后累计的时长，不含本帧，由状态机维护、`CharacterMotor` 每帧回填进上下文，状态据此实现「持续 N 秒后转换」这类规则。
- 状态机**不对外暴露状态转换边沿**，边沿信息无法跨客户端复现；需要落地这类边沿的表现层自行比较相邻两帧快照，本地与远程才有一致语义。
- `CharacterMotor` 在移动前读取 `CharacterController.isGrounded` 决定跳跃许可，依次处理跳跃、目标水平速度、加减速与空中控制和重力，每帧只调用一次 `CharacterController.Move`，再清除顶碰上升速度、处理接地拉力、维护非跳跃离地计时并更新代码状态。
- 运动链路按帧长积分，起跳在按下当帧生效，动画权重直接取输入幅度。松开输入后物理速度按配置的减速度衰减。
- Animator 的 Grounded 状态通过 Direct 混合树组合 Idle、Run、Sprint，Run 与 Sprint 各使用一个方向混合树；`Rising` 与 `Falling` 使用 Jump 片段，落地首帧重置为待机权重，下一帧恢复运动权重。
- `CharacterAnimator.Initialize` 使用 Animator 已绑定的 Controller，关闭 Root Motion、执行 `Rebind` 并初始化参数。`Apply` 写入方向、接地和运动权重；`LocomotionWeight01` 夹取到 `0..1`。模型重绑读取视觉 Prefab 已配置的 Animator，沿用 Inspector 配置的 Controller 资产和根对象的运动驱动。

`CharacterMotion` 是 `CharacterMotor` 输出给 `CharacterAnimator` 的单帧表现快照，字段为离散状态 `State`、角色自身坐标系的移动方向 `LocalDirection` 和移动权重 `LocomotionWeight01`。`IsGrounded` 与 `WantsSprint` 由 `State` 派生。网络传输该快照的字段约定见 `../Multiplayer/Sync_Protocol.md`。

`CharacterMotionSnapshot`（`Animation/CharacterMotionSnapshot.cs`）是其中**能够跨客户端复现**的那部分，也是网络传输的唯一格式，只含上述三个字段。远程角色经 `PlayerCharacterController.ReceiveRemoteMotion(CharacterMotionSnapshot)` 接收后构造表现快照，表现层只依赖该结构体的字段。

## 编辑器动画配置

共用逻辑资产为 `Assets/Materials/Models/Resources/CharacterLocomotion.controller`。在 Animator 窗口维护混合树、方向采样位置与跳跃转换。

- Grounded 的 Direct 混合树使用 `IdleWeight`、`RunWeight`、`SprintWeight`，运行时三者之和为 `1`。
- Run 与 Sprint 均为 `2D Freeform Directional`，使用 `MoveX`、`MoveY`，各有十个方向采样点。
- `Grounded` 布尔参数为 false 时进入 Jump，为 true 时返回 Grounded。两个转换均使用固定过渡时长并关闭 Exit Time，时长见共用 Controller 资产。返回转换以目标状态为中断源，落地过渡期间再次起跳时由 Grounded 上的起跳转换当帧中断返回过渡，不等过渡播完。
- 两份完整角色 Prefab 的根 Animator 使用 Normal 更新模式，在 Update 阶段采样动画参数，与 Update 中写入的运动和接地信号同帧，不会因物理固定步长采样错过单帧落地信号。

每个角色的动画片段在对应 `AnimatorOverrideController` 的 Inspector 中配置：

| 角色 | 覆盖资产 |
|---|---|
| 华丽飞踢 | `Assets/Core/Animations/Characters/娜娜莉（华丽飞踢）.overrideController` |
| 学园之星 | `Assets/Core/Animations/Characters/娜娜莉（学园之星）.overrideController` |

每份资产覆盖 22 个槽位：`__Idle`、`__Jump`、十个 `__Run_` 方向槽位和十个 `__Sprint_` 方向槽位，全部绑定有效片段。对应角色的完整角色 Prefab 的 Animator 引用该覆盖资产。替换角色动画时选择覆盖资产，在 Inspector 的对应槽位指定片段；调整混合或转换规则时编辑共用 Controller。

`CharacterVisual` 保存 Animator、主输入相机、相机列表、监听器列表、相机控制器列表、单机角色控制器、运动碰撞体与骨骼跟随配置。`PlayerCharacterController` 只保留运动依赖与动画驱动入口；模型重绑直接读取视觉 Prefab 已配置的 Animator 和相机参考。Controller 资产生命周期归资源系统管理，同一覆盖资产可供多个 Animator 使用，各实例独立维护动画参数。

两份完整角色 Prefab 都是 `Assets/Core/Prefabs/Characters/CharacterRig.prefab` 的 Prefab Variant。`CharacterRig` 保存 `CharacterController`、`CharacterVisual`、`PlayerCharacterController`、`PlayerSpawnPointReceiver`，以及 `Main Camera` 与 `LocalGamePlayModule` 两个嵌套 Prefab 实例；Variant 只保存模型层级、根节点 `Animator` 与模型相关覆盖，即 Animator 的 Avatar 与 Controller、`CharacterVisual` 的发辫骨骼与初始姿势、`PlayerCharacterController` 的 Animator 引用和 `CharacterController.center`。相机、控制器与出生点接收逻辑只在 `CharacterRig` 维护一份。

## 人形映射与面部骨骼

华丽飞踢的模型导入配置位于 `Assets/Materials/Models/Character/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`。该模型的 `mouth` 是脸部控制根，其下挂嘴唇、嘴角和牙齿控制骨骼，不映射为 Humanoid 的 `Jaw`。

该配置通过 `ModelImporter` 保存原 Avatar 的人形描述，`humanName == "Jaw"` 的映射为空，`autoGenerateAvatarMappingIfUnspecified` 关闭，其余人形映射保留。完整角色 Prefab 共用该 Avatar，引用与导入约定见 `../Project/Project_Guide.md` 的“角色表现资源”。

映射为 `Jaw` 时，`mouth` 在通用人形动画求值中偏离初始姿势，引起嘴部蒙皮向下变形。该骨骼的局部旋转变化驱动蒙皮位移，`mouth.localPosition` 不变与脸网格无 BlendShape 均不排除这种位移。诊断时在同一动画姿势下用 `SkinnedMeshRenderer.BakeMesh` 烘焙网格，再仅恢复 `mouth.localRotation` 后重新烘焙，对比顶点即可隔离该骨骼的影响。

重新导入或替换该模型时核对 `mouth` 未重新进入 Jaw 映射，并保持显式映射及关闭自动补映射的配置。

## 相机与移动方向

本地网络角色的 `PlayerCharacterController.inputSpace` 指向本地角色 Prefab 中的 Camera。`CharacterMotor` 取该 Transform 的水平 forward 和 right，把输入转换成世界方向，相机偏航同步改变前进方向。镜头直指正上方或正下方时 forward 没有水平分量，`CharacterMotor` 用水平 right 与世界上方叉乘还原水平朝向，前进与横移在该视角下仍按 yaw 生效。

`ThirdPersonCamera` 只在本地拥有者一侧工作。玩法场景中的 `Camera` 对象保持停用，联机表现模式收拢全部非本地网络相机和多余的 `AudioListener`。

相机保留在角色 Prefab 内。`ThirdPersonCamera` 在组件的 `LateUpdate` 时点读取当前配置，同步处理输入、角色朝向、物理查询与相机 Transform 写入；缩放距离在输入处理时写回组件字段 `distance`，Inspector 的运行期修改直接参与本帧计算。组件持有的 `CameraOrbitState` 独立缓存镜头世界旋转，角色父节点转向后不读取被父级带动的 `transform.rotation` 作为插值起点。角色朝向跟随轨道的水平 yaw。镜头旋转使用 `1 - exp(-smoothSpeed * deltaTime)` 的指数插值系数，位置使用显式帧长的 `Vector3.SmoothDamp` 平滑焦点到镜头的相对偏移。

观察焦点由 `targetOffset` 抬到胸口高度。镜头高度以目标根节点碰撞体的包围盒为基准：底面是脚部水平面，顶面是仰视升高的上限。`lookUpBase01` 在脚部平面与焦点之间取升高起点，默认取观察焦点：平视时镜头停在焦点高度、视线穿过焦点，角色头顶落在画面中心；仰视时随俯仰从焦点升到碰撞体顶部，水平距离按轨道余弦收拢；俯视时在起点上按轨道抬高。目标没有碰撞体时保持原轨道。俯仰角下限配置为允许镜头抬头到垂直正上方，取值在相机 Prefab 的 `ThirdPersonCamera` 上。

避让顺序为「期望轨道偏移 → 高度范围（脚部平面到碰撞体顶部） → 相对偏移平滑 → 最终候选方向 SphereCast → 写回裁剪偏移」。高度限位只在期望偏移上约束，平滑结果不做二次夹取，候选向量同时是 SphereCast 的检测路径。球形检测忽略目标及其所有子碰撞体和 Trigger，命中数组填满时重查，极端密集情况使用 `SphereCastAll` 兜底。`RaycastHit.distance` 已是球心行进距离，只保留接触余量。受阻时防穿墙优先于 `minDistance`；裁剪不改写用户期望 `distance`，同时清空受阻的平滑速度，障碍消失后平滑退回期望轨道。未按 Alt 时每帧夹取期望缩放距离，滚轮事件只改变期望值。

起始检测球与障碍重叠时，仅在焦点位于障碍包围盒外、沿分离平面外法线单调远离且最终球体完全退出时，忽略该零距离命中；其他障碍裁短路径后重新核验退出条件。焦点位于包围盒内部或无法证明安全退出时保守阻挡。检测只约束焦点至候选球心的路径，不覆盖相机整个近裁剪面。

## 高度与物理

网络出生点位于地形附近。Mirror 生成网络根后，`CharacterMotor` 持续计算重力并调用 `CharacterController.Move`。接地状态来自 `CharacterController.isGrounded` 和碰撞标志。

`SceneChanger` 在场景组加载完成后广播 `PlayerSpawnEventSO`，玩家根上的 `PlayerSpawnPointReceiver` 停用 `CharacterController` 后写入广播位置；网络玩家只处理本地拥有者，远端玩家继续由网络同步驱动。移动链路本身不做运行时位置传送或高度钳制，出生位置、`CharacterController` 尺寸、地形高度和重力共同决定落地结果。

## 输入归属

`PlayerCharacterController` 是普通 `MonoBehaviour`。对象存在 `NetworkIdentity` 且客户端已经连接时，仅 `isLocalPlayer=true` 的实例读取输入。单机角色没有 `NetworkIdentity`，使用相同的移动代码。

`Awake` 只在承担运动的控制器上建立运动对象：同对象的 `CharacterController`、`CharacterMovementSettings` 与 `NetworkIdentity` 在此解析一次，`CharacterMotor` 随即创建。专用服务器不创建运动对象；挂在网络根下的视觉实例不承担运动，其控制器由表现层在激活前停用。

视觉实例的动画与输入参考通过 `BindModel(animator, inputSpace)` 一次传入，由 `CharacterPresentationService` 在装配完成后调用，`UnbindModel` 在销毁视觉实例前调用。`Update` 在视觉已绑定、且本机是该角色模拟者时读取输入、执行移动并应用动画；远程玩家的 `LateUpdate` 只应用网络快照。控制器不自行查找模型，也不缓存身份存在与否的标志。

## 输入系统与光标规则

项目输入统一走 Input System 包，Player Settings 的 Active Input Handling 为 `Input System Package (New)`。

- 输入资产是 `Assets/Core/Input/PlayerControls.inputactions`，包含单张动作表 `Player`，动作覆盖移动、视角、缩放、疾跑、跳跃、攻击、光标释放/锁定与测试音效，移动为键鼠复合与手柄左摇杆。
- 包装类 `Assets/Core/Input/PlayerControls.cs` 由 `.inputactions` 的导入器按 `.meta` 的 `generateWrapperCode` 生成，JSON 内嵌在代码里，不需要在场景或 Prefab 里拖引用。
- `CharacterInputReader` 负责输入量纲换算，把鼠标位移与滚轮读数换算成 `ThirdPersonCamera` 的 `sensitivity`、`scrollSpeed` 使用的量纲。滚轮换算常数按 Windows 每格标定，跨平台需要重新标定。
- 输入实例按需创建：专用服务器分支和远程玩家分支在读取输入前返回，不创建 `PlayerControls`。`PlayerCharacterController`、`Attack`、`ThirdPersonCamera` 与 `AudioTriggerManager` 各自持有 `CharacterInputReader`；`Attack` 在组件 `Update` 时点按需读取输入，停用时释放；`ThirdPersonCamera` 在组件 `LateUpdate` 时点按需读取输入，停用或目标失效时释放，恢复后按需重建。角色控制器在 `OnDestroy` 释放实例。
- 键鼠默认映射：WASD 与方向键移动、左右 Shift 疾跑、空格跳跃、鼠标左键在光标锁定时攻击、未锁定时重新捕获、Escape 释放光标、Alt 自由光标、反引号触发测试音效。
- `ThirdPersonCamera` 的光标规则：`lockCursor` 为真时进入播放即锁定并隐藏光标；Escape 释放；需要锁定时左键点击重新捕获；按住 `Alt` 期间强制释放并显示光标，同时忽略鼠标转动与滚轮缩放，此时左键用于操作 UI。
- 松开 `Alt` 时按进入前的意图恢复：进入前已锁定且窗口有焦点才重新锁定，进入前已用 Escape 释放过则保持释放。窗口无焦点时不抢回鼠标。
- 锁定状态发生跳变的那一帧跳过鼠标增量，避免光标回中造成的镜头跳变。
- `CameraCursorController` 记录全局光标的当前相机持有者。未初始化或已经交出所有权的组件停用时不释放其他相机的光标；重新启用按 `lockCursor` 重新初始化，左键重新捕获丢弃当帧鼠标增量。外部解锁后，左键捕获重新置为锁定状态。目标失效时相机暂停并释放其输入、光标，可通过 `SetTarget` 恢复。
- `ThirdPersonCamera` 的角色朝向纠正仅在 `rotateTarget` 为真且存在移动输入时生效。`CameraRotationMath` 积分连续速度律 `dr/dt = -min(k*r, v)`，其中 `k` 取 `targetRotateSmooth`、`v` 取 `targetRotateSpeed`。剩余角差大于 `v/k` 时先匀速走到该阈值，余下帧长按指数收敛；一帧跨越阈值时分段积分，再用 `Quaternion.RotateTowards` 写入。零速率、零限速或零帧长不转向。
- `ThirdPersonCamera` 的可配置字段按作用分为目标、环绕、角色朝向与避让四组，Header 只写组名，Tooltip 描述字段作用与生效条件。
- `EventSystem` 使用 `InputSystemUIInputModule`，其 `CursorLockBehavior` 为默认的 `OutsideScreen`，操作 UI 需要先按住 `Alt` 释放光标。
- `Assets/Plugins/Mirror/` 中的示例与部分组件使用旧输入 API，均不在构建场景引用内。

## 准心交互

`CharacterInputReader.PressedSlot` 将 `Hotbar1`、`Hotbar2`、`Hotbar3` 映射为槽位下标。`Attack.Update` 先处理本地玩家的槽位输入。选中投掷物后再次按同一键取消，切换槽位时处理目标道具。释放光标后可以操作槽位，点击场景重新锁定光标。重试、角色失效和场景卸载时清除选择。

开局后，`Attack.LateUpdate` 从本机镜头方向生成轨迹。初速大小为最大同高射程与重力加速度乘积的平方根。预览和 `BarrelFlight` 共用 `ProjectileLaunchPack.Position` 与逐物理步胶囊扫掠。锁定光标时，选中油桶的左键只执行投掷，投出时固定范围倍率。模型按累计时间绕自身纵轴旋转。运动学触发器补充扫掠检测，忽略投掷者和触发区。首次实体接触按世界坐标发布 `BarrelExplosion`，平台接触同时结算方块破坏，飞行超时直接回收。

`Attack` 位于独立的 `LocalGamePlayModule.prefab`。联机时组装链路只为本地拥有者实例化该模块，并把 `Attack` 绑定到玩家根和本地视觉输入相机，远程角色不装配；单机角色的模块随 `CharacterRig` 嵌在完整角色 Prefab 内，由模块在启动时按视觉层相机自行绑定。`Attack.Update` 先通过 `AttackSync.IsLocalCharacter()` 排除远程角色，再检查攻击拒绝状态、`AttackPressed` 与光标锁定；按住 `Alt` 或按 `Escape` 释放光标后，左键留给 UI。公开方法 `AttackFromCrosshair()` 同步完成本地破坏并返回 `AttackResult`，网络发送与表现事件由输入流程处理。

`Attack` 的攻击拒绝状态初值为 `true`。组件在 `OnEnable` 订阅开局与重试事件，在 `OnDisable` 解除订阅并释放输入；收到开局事件时允许攻击，收到重试事件时恢复拒绝状态。开局事件由 `ArenaStartTrigger` 广播：进入触发器的玩家数达到 `NetworkManager.singleton.numPlayers` 时广播，随后放开平台刚体、开启围栏并按 `oneShot` 结算区域破坏。组件停用期间不接收事件，重新启用后保留原有拒绝状态；拒绝状态下输入流程在读取攻击输入前返回。

`Attack.AttackFromCrosshair()` 读取 `StatsManager.RequiredInstance.Stats.AttackRangeMultiplier`，调用 `VoxelPlatformDestruction.RequiredInstance.DestroyFromAimWithRangeMultiplier`。该入口从常驻组件的 Inspector 配置读取攻击距离、命中层与基础破坏半径，实际水平破坏半径等于基础半径乘以玩家倍率。射线以相机位置为起点、相机朝向为方向，检测距离取角色根节点到相机的距离再加上配置的攻击距离。入口内部执行射线查询、自身层级与碎块层过滤、最近有效平台筛选和命中方块解析。

射线命中最近的有效合并平台后，`AttackResult` 返回世界空间 `HitPoint`、世界空间 `BlockCenter`、命中点的平台局部位置 `PlatformLocalPosition`、命中方块的位置键 `PlatformLocalBlockKey`、平台登记 ID、实际半径与破坏数量；射线未命中平台时两个世界位置为空。破坏以命中方块中心为圆心，按世界 XZ 平面圆形筛选方块中心，Y 高度不设上限。从圆心所在的世界 chunk 列向邻接列扩展，只检查与圆相交的候选列，再按中心水平距离精确判断。显式接口 `DestroyAt`、`DestroyAtKey` 与 `DestroyFromRay` 使用调用方传入的世界半径，网络请求的半径按载荷结算。

`Attack.Update` 在本地破坏后构造 `AttackRequestPack`，通过 `AttackSync` 查找本地玩家、维护网络组件缓存并调用 `CommandAttack`，随后发布 `DestructionEventSO`。载荷中的 `PlatformLocalPosition` 是真实命中点，`PlatformLocalBlockKey` 是命中方块的位置键，两者都相对目标平台根节点，`Radius` 是世界单位。本地破坏、服务器转发与远端复算的网络链路见 `../Multiplayer/Sync_Protocol.md` 的「破坏事件」一节。


## 玩家数值与生命值

- `StatsManager`（`Assets/Core/Scripts/Character/Stats/`）挂在常驻场景的 `PlayerStatsManager` 对象上，是 `YSingleton` 单例，持有本机玩家的运行时 `PlayerStatsModel`。初始值来自 `Assets/Core/SO/Stats/PlayerStats.asset`（`PlayerStatsSO`），运行时修改只经过 `StatsManager` 的写入口。
- `PlayerStatsModel` 保存当前生命、生命上限、攻击伤害、移动速度与攻击范围倍率，当前生命钳制在 `0` 到上限之间，自身不声明事件。攻击范围倍率由 `PlayerStatsSO` 提供初始值，`MultiplyAttackRange` 乘算当前倍率，`AddAttackRange` 增加当前倍率，结果最低为 `0.1`。`StatsManager` 在每个写入口广播事件资产：生命值与上限变化播 `Assets/Core/SO/Events/HealthChangedEvent.asset`，伤害、速度或范围倍率变化播 `StatsChangedEvent.asset`，两者都是 `VoidEventSO`。
- `PlayerDamageController` 与 `StatsManager` 挂在同一常驻对象上。它订阅 `Assets/Core/SO/Events/PlayerDamagedEvent.asset`（`PlayerDamagedEventSO`）扣除生命，生命归零时打开常驻场景的 `GameOverCanvas` 并忽略后续伤害；收到重试请求时先回满血，再由 `SceneChanger` 重载当前场景组。
- `GameOverCanvas`（`Assets/Core/Scripts/UI/GameOverCanvas.cs`）是死亡画布组：`Show` 打开界面、释放光标并暂停游戏，`Hide` 收起并恢复时间；`RETRY` 按钮复用 `RetryButton` 广播重试事件，`SceneLoadedEvent` 到达后画布自动收起。它不经过 `UIManager` 与 `ToggleCanvasEventSO`，显隐由组件直接控制。占位视觉由内置 UI Sprite 与 TMP 默认字体组成，不引用美术资源。
- 伤害源只调用 `PlayerDamagedEventSO.OnPlayerDamaged(damage)` 上报数值，不感知数值系统。HUD 画布上的 `HealthView` 托管纯 C# 的 `HealthController`，它订阅 `HealthChangedEvent.asset` 刷新 `HP:当前/上限` 文本。
- 每个客户端只维护本机玩家的一份数值，远端代理不参与扣血与死亡判定，血量不做跨端同步。

## 目录约定

- 角色脚本按功能归入 `Assets/Core/Scripts/Character/` 根目录与 `Input/`、`Movement/`、`Movement/States/`、`Animation/`、`Presentation/`、`Stats/`、`StateMachine/`；根目录放 `PlayerCharacterController`、`PlayerSpawnPointReceiver` 与 `GameplayModule`。移动参数随运动代码，动画驱动位于 `Animation/`，角色覆盖资产位于 `Assets/Core/Animations/Characters/`。
- 通用分层状态机框架归入 `Assets/Core/Scripts/Character/StateMachine/`，带独立程序集 `Core.FrameWork.StateMachine`，`autoReferenced` 使其可被运行时与测试引用；角色专用的状态节点留在 `Movement/States/`，不放进框架目录。新增状态的写法和联网需同步改动的清单见该目录 `README.md`。
- 相机位于 `Assets/Core/Scripts/Camera/`。
- 攻击组件位于 `Assets/Core/Scripts/Gameplay/Interactions/`，相机组件与轨道、光标、避让、旋转计算对象位于 `Assets/Core/Scripts/Camera/`。
- 网络脚本位于 `Assets/Core/Scripts/Networking/`：`Connection/` 放自动连接，`Sync/` 放角色编号、运动、音频、破坏与攻击同步，`CharacterPresentation/` 放角色表现装配。
- 第三方插件统一放 `Assets/Plugins/`：`Mirror/` 带 asmdef，`DynamicBone/` 无 asmdef，编译进 `Assembly-CSharp-firstpass`，被角色 Prefab 以 GUID 引用。
- 测试目录与运行时代码同构：`Assets/Tests/PlayMode/Camera/` 对应程序集 `Core.Camera.PlayModeTests`，`Assets/Tests/PlayMode/Networking/` 对应 `Core.Networking.PlayModeTests`，`Assets/Tests/Editor/` 对应 `Core.EditorTests`。移动脚本必须连同 `.meta` 一起移动，保持 Prefab 与场景引用有效。

## 验证覆盖

`Core.EditorTests` 覆盖地面状态、起跳、最高点、下降、平台边缘掉落、落地，以及同步状态编号冻结；其中 `HierarchicalStateMachineTests` 覆盖分层框架的启动下钻、子树内兄弟切换、父状态发起转换时退出活动子状态、同帧完成转换、目标等于当前叶子时不重复触发钩子，以及回到祖先时重建默认分支。`CharacterUpdateLoopTests` 覆盖显式模型绑定、解绑后保留空引用、重绑时沿用运动驱动、Inspector Controller 引用保持、共享覆盖资产的参数独立性、运动权重夹取、落地首帧重置，以及两份覆盖资产的 22 个槽位和两份完整角色 Prefab 引用完整性。`Core.Camera.PlayModeTests` 与 `Core.Networking.PlayModeTests` 覆盖父子相机世界旋转、近墙裁剪、抬高后的路径、自身碰撞体下的避让、障碍移除恢复、起始重叠安全退出及双墙裁剪、光标交接、启停与外部解锁后捕获、目标销毁重绑，以及限速积分一致性、暂停后平滑恢复、仰视升到碰撞体顶部、平视高度落在升高起点、竖直仰视朝向与组件默认俯仰范围允许垂直仰视。网络表现测试同时覆盖模型延迟挂载时已配置 Controller 的绑定与初始化。

两套角色视觉源各播放全部配置片段
