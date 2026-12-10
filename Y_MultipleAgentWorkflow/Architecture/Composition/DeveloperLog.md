# Architecture.Composition 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-12-10：组件唯一性规范写入 RULES 与 Guide

- `RULES.md` 的代码修改新增一条：不使用 `DisallowMultipleComponent`，全场景唯一用 `YSingleton`，同物体唯一由场景与 Prefab 的装配决定。
- 同批代码：`CharacterVisual`、`CharacterSelectButton`、`VoxelPlatformBakeExclusion`、`FragmentBurst` 去掉该特性，`VoxelPlatformBakeExclusion` 的 `AddComponentMenu` 一并移除；`AutoStartClient` 改为 `YSingleton<AutoStartClient>`，重复实例在 `Awake` 中停用并销毁。依据：`Assets/Core/Scripts/Character/Presentation/CharacterVisual.cs:10`、`Assets/Core/Scripts/UI/CharacterSelectButton.cs:11`、`Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformBakeExclusion.cs:9`、`Assets/Core/Scripts/VoxelPlatform/Fragments/FragmentBurst.cs:10`、`Assets/Core/Scripts/Networking/Connection/AutoStartClient.cs:11`。
- `Composition_Guide.md` 新增 §3.7，说明该特性只约束同一个 GameObject，不提供全局唯一；文档内目录与触发线索同步。`Composition/Router.md` 的任务线索与能力边界、`Architecture/Router.md` 与根 `Router.md` 的功能域路由按同一线索补充。
- 依据：`Assets/Core/Scripts/` 无 `DisallowMultipleComponent`，`Assets/Plugins/Mirror` 的 44 处属于第三方包；`Assets/Core/Scripts/Common/YSingleton.cs:25` 的重复实例处理是现有的全场景唯一机制。
- 维护计数：本轮为代码规范整理，Composition 计数保持 `4/5`。

## 2026-12-01：组件自持状态与体素平台显式依赖

- `Attack` 与 `ThirdPersonCamera` 各自持有输入读取器、网络桥与运行状态，事件订阅、输入释放与攻击拒绝状态在组件回调内完成；`AttackService` 与 `CameraService` 已删除，组件上随之移除的公开只读属性不再存在。依据：`Assets/Core/Scripts/Character/Interactions/Attack.cs:35`、`:37`、`:39`，`Assets/Core/Scripts/Camera/ThirdPersonCamera.cs:84`。
- 体素平台新增 `VoxelPlatformResources`，持有平台根变换与三个生成节点并提供静态 `Release`；`VoxelPlatformRenderer` 实现 `ISerializationCallbackReceiver`，烘焙与重建结束后把节点引用回写序列化字段；`VoxelPlatformRuntime` 与烘焙流程改为接收显式依赖。依据：`Assets/Core/Scripts/VoxelPlatform/VoxelPlatformResources.cs:6`，`VoxelPlatformRenderer.cs:13`、`:89`，`VoxelPlatformRuntime.cs:28`、`:35`，`Baking/VoxelPlatformBaking.cs:13`。
- `Composition_Guide.md` 的触发线索、§2.1、§2.2、§2.4、§2.5、§2.6 与 §3.2 按当前实现逐条复核：单例清单核对为九个；§2.2 校验入口改为按类别举例，删除不存在的 `SceneToggler`；§2.4 改为实际使用可空 `Instance` 的六处路径；§2.5 与 §3.2 去除历史语气。Router 的任务线索与能力边界同步。
- 纯文档维护，维护计数保持 `4/5`。

## 2026-11-30：调用点过度防御判空清理（平台外 11 个文件）

- `NetworkCharacterManager`：`ValidateReferences` 补 `standalonePlayer` 与 `standaloneCameras`、`standaloneCameraControllers`、`standaloneListeners` 的容器及元素断言；删除 `standalonePlayer` 的 5 处调用点判空、三个循环内的元素判空，以及 `IsValidCharacterId` 中已由 `ValidateReferences` 保证的容器与元素判空，保留下标范围检查。
- `UIManager`：删除 `toggleCanvasEvents` 容器判空，按已断言的集合直接遍历；`CollectInputBindingRequests` 直接使用已断言的动作引用。
- `CharacterPresentationService`：删除 `player`、`CharacterVisual` 与 `InputCamera` 的调用点判空与不可达回退；`presentations` 字典值判空删除，保留的 `Instance` 判空补销毁期注释。
- `InitialLoad`、`AudioPlayerManager`、`Attack`、`CharacterBoneFollower`：删除已断言字段上的调用点兜底；`Attack` 在 `Awake` 解析玩家根与射线参考的默认值后，调用点直接解引用。
- `InventoryManager`：掉落的场景归属改用 `SceneChanger.RequiredInstance.GetCurrentScene()`，删除单例缺失回退。
- `PlayerSpawnPointReceiver`：`Awake` 断言 `movementCollider` 必填，删除 4 行内 3 处判空并写明缺失后果。
- `Loot`、`ESCMenuManager`：`Loot.item` 补留空语义注释（为空时不可拾取、不覆盖外观）；`ESCMenuManager._currentScene` 的判空补首次场景加载完成前的运行时状态说明。
- 验证：Unity 2022.3.62f3 编译无 CS 错误，控制台仅既有 KCP 掉线提示；EditMode 全量 88 项、65 通过、23 失败，失败集合与既有失败一致且这些测试类不引用本轮改动类型，详见 Project 开发记录同日条目。
- 维护计数：`1/5 -> 2/5`。

## 2026-11-16：建立组合与空值处理约定

- 单例基类 `YSingleton<T>` 新增 `RequiredInstance`：未注册或已销毁时抛出带类型名的 `InvalidOperationException`；`Instance` 保留允许暂缺语义。
- 必填序列化引用统一改为 `Debug.Assert`，消息保留字段名与缺失后果；覆盖 `SceneChanger`、`SceneToggler`、`InitialLoad`、`VoxelPlatformRegister`、`VoxelPlatformBlastTrigger`、`VoxelPlatformDestruction`、`AudioPlayerManager`、`AudioTriggerManager`、`Attack`、`NetworkBlastManager`、`NetworkCharacterManager`、`CharacterMotionSync`、`CharacterIdSync`、`UIManager`、`ESCMenuManager`、`GameOverCanvasManager`、`RetryButton`、`ESCButton`、`CharacterSelectButton`、`ButtonSceneToggler`。
- 删除已校验字段上的调用点判空与静默过滤；`VoxelPlatformDestruction` 用 `subscribed` 就绪标记替代 `OnDestroy` 中的资产二次判空。
- 必需依赖迁移到 `RequiredInstance`：`TimeManager`、`SceneChanger`、`VoxelPlatformDestruction`、`UIManager`、`NetworkCharacterManager`、`AudioPlayerManager`；`UIManager.Report`、`ICanvasManager.RefreshCanvaOrder`、`CharacterIdSync.OnStopClient` 等允许暂缺路径保留 `Instance` 并注明原因。
- 验证：以 Unity 2022.3.62f3 的 Roslyn 与 `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp` 编译 `Assembly-CSharp`，退出码 `0`，仅保留既有 `AutoStartClient` 未使用字段警告；场景与 Prefab 中 `SceneChanger`、`InitialLoad`、`VoxelPlatformRegister`、`VoxelPlatformBlastTrigger`、`Attack`、`AudioPlayerManager`、`NetworkCharacterManager`、`NetworkBlastManager`、`CharacterMotionSync` 的必填引用逐项核对为非空。工程由已打开的 Unity 编辑器持有锁，未运行 EditMode 与 PlayMode 测试。
- 维护计数：`0/5 -> 1/5`。
