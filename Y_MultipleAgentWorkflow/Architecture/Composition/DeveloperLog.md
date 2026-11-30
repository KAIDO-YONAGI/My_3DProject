# Architecture.Composition 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-11-30：组件服务的实例归属与资源生命周期

- `Attack` 与 `ThirdPersonCamera` 直接持有各自的普通 C# 服务，服务以私有字段保存所属组件、输入读取器、运行状态与辅助对象。构造阶段只保存引用并创建读取器和辅助对象，输入、光标与物理查询按组件回调时点执行。依据：`Assets/Core/Scripts/Character/Interactions/AttackService.cs:12`、`:22`，`Assets/Core/Scripts/Camera/CameraService.cs:10`、`:27`。
- 事件订阅、退订与输入释放由攻击服务承担；相机服务负责暂停时交还光标并释放输入。拒绝值与相机启动标记按服务实例保留，组件销毁调用其服务的资源释放入口。依据：`Assets/Core/Scripts/Character/Interactions/AttackService.cs:44`、`:51`、`:60`，`Assets/Core/Scripts/Camera/CameraService.cs:22`、`:107`、`:113`、`:121`。
- 本轮 EditMode 52/52、PlayMode 46/46 通过，零失败、零跳过，作业分别为 `f02a4c0d46424838b0f68c724d8b3b46`、`415b0a03527a40988370559df4c5badd`。Unity 域重载完成，`read_console` 的 error 数为零。
- `Composition_Guide.md` §2.6 与 Router 描述组件服务的实例归属，单例清单与允许暂缺路径对照当前实现；维护计数 `3/5 → 4/5`。

## 2026-11-30：玩法服务装配与实例上下文

- `GameplayServiceManager` 装配 `GameplayServiceScope`，普通 C# 攻击与相机服务沿组件原回调时点执行。上下文保存具体服务引用，常驻宿主退出时组件仍能完成退订和输入释放。依据：`Assets/Core/Scripts/Gameplay/GameplayServiceManager.cs:6`、`GameplayServiceScope.cs:7`，`Assets/Tests/PlayMode/Camera/GameplayServiceLifecycleBehaviourTests.cs:65`。
- 单场景与隔离测试通过同一工厂取得独立作用域。上下文创建不读取输入、不执行物理查询，输入动作仍按首次读取创建。依据：`Assets/Core/Scripts/Gameplay/GameplayServiceManager.cs:10`，`Assets/Tests/Editor/GameplayServiceLifecycleTests.cs:63`。
- `VoxelPlatformDestruction.OnSingletonInitialized` 校验射线容量关系并创建内部服务，组件继续持有配置、平台注册与事件订阅。依据：`Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs:87`。
- EditMode 52/52、PlayMode 46/46 通过，作业分别为 `b80252a43f0f4190be5b012623a16298`、`8947b68285264972af440703d1fee1eb`。`Composition_Guide.md` 与 Router 同步当前作用域与允许暂缺路径；维护计数 `2/5 → 3/5`。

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
