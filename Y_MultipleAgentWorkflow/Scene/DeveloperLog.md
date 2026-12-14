# Scene 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-12-14：常驻快捷栏、粒子池与平台接触

- Unity 场景查询确认 `PersistentScene` 中的 `HotbarCanvas` 持有三个槽位，音效和粒子订阅同一命中事件。`VoxelArena` 的三个油桶和四个倍率样本均引用道具配置与 `LootEvent`。
- `Assets/Tests/PlayMode/Camera/AttackServiceBehaviourTests.cs` 的 `FlightPublishesOnceAtPlatformSurface` 和 `WallImpactHasNoPlatform` 通过，覆盖平台上下表面、侧面及非平台实体。
- 维护计数：`4/5 → 5/5`。对照常驻场景、玩法场景和 `VoxelPlatformDestruction.DestroyFromContact` 复核 `Scene_Guide.md` 的快捷栏、表现和接触结算，计数归零为 `0/5`。

## 2026-12-10：VoxelArena 范围拾取物

- `VoxelArena` 的 `AttackRangeLoot` 根节点包含乘算与加算拾取物样本，实例引用 `Assets/Core/Prefabs/Inventory/AttackRange/` 的 Prefab。模型、触发器与效果参数由 Prefab 提供。依据：`Assets/Core/Editor/RangeLoot/RangeLootAssetBuilder.cs` 的 `PlaceArenaSamples`。
- 立体字朝向本地相机并轻微浮动，拾取后直接修改本地玩家的水平攻击范围倍率。依据：`Assets/Core/Scripts/Gameplay/Inventory/LootPresentation.cs:6`、`AttackRangeLoot.cs:23`。
- 验证记录为 `Tools/RangeLoot/validation.json`，场景样本数为 4。
- 维护计数：`3/5 → 4/5`。

## 2026-12-01：Scene 文档按当前场景与脚本复核

- 场景列表按 `ProjectSettings/EditorBuildSettings.asset` 补入 `Assets/Core/Scenes/VoxelArena.unity`，启用顺序为 InitialScene、PersistentScene、VoxelArena、MultiplayerSampleScene、MultiplayerSampleScene 1。依据：`ProjectSettings/EditorBuildSettings.asset:9`、`:12`、`:15`、`:18`、`:21`。
- 场景往返链按 `SceneToggler` 的 `sceneToLoad` 引用更正：`MultiplayerSampleScene` 载入 `VoxelArena`，`VoxelArena` 载入 `MultiplayerSampleScene`，`MultiplayerSampleScene 1` 载入 `MultiplayerSampleScene`。依据：`Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity:635` 的 `sceneToLoad` 引用 `VoxelArena.asset`，`Assets/Core/Scenes/VoxelArena.unity:3008` 与 `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene 1.unity:530` 的 `sceneToLoad` 引用 `MultiplayerSampleSceneSO.asset`。
- 常驻层职责与根分组按当前场景更正：`PersistentScene` 根为 `Managers`、`Canvases` 两组与 `LocalCharacter` Prefab 实例，`HUD` 位于 `Canvases` 下，网络出生点在玩法场景。依据：`Assets/Core/Scenes/PersistentScene.unity:3798` 的 `m_Roots`，以及 `:2089`、`:1672`、`:308` 的节点名。
- 场景配置资产删除 `SaveKey` 与 `SceneDataForSave` 表述：`GameSceneSO` 当前字段为 `ID`、`sceneAsset`、`sceneName`、`sceneType`、`initialPosition`，工程内无这两个标识符的引用。依据：`Assets/Core/Scripts/SO/GameSceneSO.cs:14`、`:18`、`:22`、`:24`、`:25`。
- 场景相机与出生点描述按场景 YAML 更正：`MultiplayerSampleScene`、`MultiplayerSampleScene 1` 与 `MinecraftClassicPreview` 场景内无 `Camera` 组件，网络出生点位于 `MultiplayerSampleScene`。依据：三个场景的 `--- !u!20` 计数为零；`Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity:788`、`:832` 为两个 `NetworkStartPosition`。
- 文档更正：`Scene_Guide.md` 同步场景列表、加载链路初始位置、常驻层根分组、场景相机与出生点描述、运行期配置取值位置；`Scene/Router.md` 的地形证据路径改为 `Assets/Materials/Terrain/`，原 `Assets/Terrain/` 不存在。
- `Scene/DeveloperLog.md` 标题后重复的 `## 维护规则` 保留一份。依据：本文件标题后的维护规则段。
- 验证：对照当前场景 YAML、`EditorBuildSettings.asset`、`GameSceneSO.cs` 与目录实际存在性；未运行编译、EditMode 与 PlayMode 测试。
- 文档与计数：本轮为纯文档与脚本注释维护，Scene 维护计数保持 `3/5`。

## 2026-12-01：场景切换流程收敛

- `SceneChanger` 移除加载进行中标记与必填引用断言。带过渡的请求在请求段播放淡入，卸载协程等待 `fadeDuration` 后再逐个异步卸载，卸载与加载都在黑屏内完成，加载完成后播放淡出并广播出生位置。依据：`Assets/Core/Scripts/Scene/SceneChanger.cs:154`、`:216`、`:304`。
- 卸载与加载的失败分支删除：不再检查场景是否仍在加载、场景是否完成加载，也不再检查场景是否加入 Build Settings；`OnBeforeSceneUnload` 钩子删除，重试回血由订阅重试事件的组件自行处理。依据：`Assets/Core/Scripts/Scene/SceneChanger.cs:206`、`:216`、`:251`。
- 文档与计数：`Scene_Guide.md` 的切换流程与场景实例对应关系同步；`Composition_Guide.md` 的单例校验清单与必填配置示例按当前实现更新。Scene 维护计数 `2/5 -> 3/5`。

## 2026-11-30：常驻场景 UI 层级整理

- `PersistentScene` 的 `HUD` 下新增场景内嵌的 `HotbarCanvas`：`Canvas`（sortingOrder 10）、`CanvasScaler`（1920×1080）、`GraphicRaycaster`、`CanvasGroup` 与 `InventoryCanvasView`，子节点 `HotBarSlots` 用 `GridLayoutGroup` 摆放 3 个 `InventorySlot` 预制件实例，槽位引用直接指向这些实例。
- `InventoryManager` 由场景根移入 `Managers`；新增 `Canvases` 根，收纳原先作为场景根的 `TestCanvas` 与 `GameOverCanvas`。
- 删除 `Assets/Core/Prefabs/UI/` 下的快捷栏与槽位预制件，快捷栏画布只存在于常驻场景。
- 文档与计数：`Scene_Guide.md` 的常驻场景职责与根分组同步。Scene 维护计数 `3/5 -> 4/5`。

## 2026-11-26：常驻场景接入物品栏与竞技场油桶拾取物

- PersistentScene：Managers 下新增 InventoryManager 节点，引用 Assets/Core/SO/Inventory/InventoryConfig.asset 与 Assets/Core/Prefabs/Inventory/Loot.prefab；场景根新增 HotbarCanvas 预制体实例，SceneRoots 登记两项新根。
- VoxelArena：出生点 (5,7,5) 附近新增 3 个 BarrelLoot 实例，SceneRoots 登记；拾取物由本地玩家进入触发器后进入快捷栏。
- 验证：两个场景静态校验 0 缺失内部引用、0 重复 ID、SceneRoots 完整；Project_Guide.md 与 Scene_Guide.md 同步场景内容与物品栏接线。Unity 编辑器导入与运行期拾取未在本任务内验证，未运行 EditMode 与 PlayMode 测试。
- 文档与计数：Scene_Guide.md 的常驻场景与 VoxelArena 职责已同步。Scene 维护计数 2/5 → 3/5。

## 2026-11-25：切场流程拆为卸载与加载两段

- `SceneChanger` 新增 `ChangeScenesRoutine` 作为切场总协程，`UnloadCurrentScenes` 不再接收目标场景参数，卸载完成后由总协程继续加载。
- 过渡时长从卸载开始时计算，卸载耗时不足时在加载前补足；无过渡的首次加载不补足。
- 出生位置广播在请求位置为零向量时回落到组件配置的初始位置。
- Scene 维护计数：`1/5 → 2/5`。

## 2026-11-20：VoxelArena 烘焙引用迁移到纯碎片 Prefab

- `Assets/Core/Scenes/VoxelArena.unity` 中六个平台的 `FragmentPrefab` 烘焙引用从 `Cube_` Prefab 迁移到同目录 `Fragments_<材质名>` 纯碎片 Prefab，共 11776 条，根对象 fileID 与碎块矩阵不变。
- 迁移后平台破坏从纯碎片 Prefab 的实例池取得碎块，`FragmentsRuntime` 收纳从池中取出或扩容的碎块实例，机制与 `../Project/Project_Guide.md` 的“圆形平台资源”一致。
- 验证：`Assembly-CSharp` 与 `Core.EditorTests` 由 Unity 2022.3.62f3 的 DotNetSdkRoslyn `csc.dll` 编译，退出码 `0`；引用迁移按 `FragmentPrefab` 行做 GUID 替换并统计，迁移前后均为 11776 条，旧 GUID 归零；未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Scene_Guide.md` 的 `MinecraftClassicPlatform` 一节同步实例池与回收语义。Scene 维护计数 `0/5 → 1/5`。

## 2026-11-16：平台破坏结算以命中方块中心为圆心

- `VoxelPlatformDestruction.TryFindNearestPlatformHit` 同时返回命中方块的平台局部中心；`ExplodeFromRay` 经平台变换换成世界中心，作为 `BreakBlocksAroundWorldCenter` 的圆心，`AttackResult.ExplosionCenter` 保留射线真实命中点。
- 原因：射线命中点常压在方块接缝上。实测命中点 `(14.51, -10.00, -0.01)` 距最近方块中心 0.4901 与 0.5101，均超过 `blastRadius` 0.45，按中心距离筛出 0 块，表现为点击无破坏。
- 验证：同次 `Assembly-CSharp` 编译退出码 `0`；未运行 EditMode 与 PlayMode 测试。
- 文档与计数：`Scene_Guide.md` 的 `MinecraftClassicPlatform` 一节同步破坏圆心。Scene 维护计数 `4/5 → 5/5`；达到阈值后对照当前实现复核 `Scene_Guide.md`，本轮更新平台破坏接口，其余章节与实现一致，计数重置为 `0/5`。

## 2026-11-16：攻击射线查询临时诊断用于定位，定位后移除

- 定位阶段给 `VoxelPlatformDestruction.ExplodeFromRay` 加了编辑器构建下的查询明细：缓冲长度与是否扩容、候选命中的忽略根判定、平台启用与注册、命中点方块解析，以及入选平台、命中距离、真实命中点、结算中心、半径和破坏数量。
- 诊断脚手架在问题定位结束后移除，查询明细日志与对应方法均不在仓库中保留。
- 验证：诊断接入期间与移除后都编译 `Assembly-CSharp`，退出码均为 `0`。
- 文档与计数：仅临时诊断，不改变射线筛选与结算行为，不增加维护计数。

## 2026-11-16：场景组与体素平台的必填引用改为断言

- `SceneChanger`：`fadeCanva`、三个事件、`player`、`firstSceneToLoad` 改为断言；新增过渡图片与菜单对象的已配置项断言；删除玩家定位、过渡图片元素与菜单对象类型的判空，`SetObjects` 直接使用 `GameObject` 转换。
- `InitialLoad.persistentScenes`、`SceneToggler.sceneToLoad`、`VoxelPlatformRegister.platforms` 与 `registerEvent`、`VoxelPlatformBlastTrigger.regions`、`VoxelPlatformDestruction.platformRegisterEvent` 改为断言；`VoxelPlatformRegister` 在 `Awake` 校验，运行时只保留场景归属检查；`VoxelPlatformDestruction` 用 `subscribed` 标记替代 `OnDestroy` 中的资产判空。
- 必需的 `SceneChanger` 与 `TimeManager` 访问改用 `RequiredInstance`。
- 验证：`Assembly-CSharp` 以 Unity 2022.3.62f3 的 Roslyn 编译，退出码 `0`；`PersistentScene` 的 `SceneChanger` 字段、`InitialScene` 的 `InitialLoad`、`VoxelArena` 的 `VoxelPlatformRegister` 与触发器引用逐项核对为非空。未运行 EditMode 与 PlayMode 测试。
- Scene 维护计数：`3/5 → 4/5`。

## 2026-10-28：平台注册事件接入破坏注册表

- 新增 `PlatformRegister` 与 `PlatformRegisterEventSO`：平台所属场景在加载完成后逐项发布平台根组件、网络 ID 与所属场景。
- `VoxelPlatformDestruction` 改为常驻场景单例，订阅注册事件维护跨场景注册表，场景卸载时按场景句柄注销该场景平台。
- 场景内平台 ID 需要在 Inspector 中显式配置，且客户端与服务器一致。
- 场景维护计数：`2/5 → 3/5`。

## 2026-10-19：碎块脱离窗口

- 现象：碎块可见之后仍停在原方块体积里，聚成方块状一坨，外观上像方块没被打掉。
- 根因：16 个预切片正好填满原方块的体积，与四周相邻方块零距离贴面。刚体一启用就被挤住，只会在原位相互挤压，飞不出来。
- 修复：`FragmentBurst` 增加 `escapeTime`。启用瞬间关闭预切片的 `MeshCollider`，按脱离时长计时后恢复，碎块先以无碰撞状态飞出原体积，再回到场景碰撞里下落。
- 验证：`Assets/Core/Scripts/Environment` 的 12 个源文件以 Unity 2022.3.62f3c1 的 `UnityEngine.CoreModule`、`UnityEngine.PhysicsModule` 编译，0 错误 0 警告。四个 Cube Prefab 的组件块补入 `escapeTime`，文档锚点仍为 90 个。
- 维护计数：`3/5 → 4/5`。

## 2026-10-19：接入碎块表现脚本

- 背景：碎块矩阵退回逻辑修好摆位后，碎块可见但停在方块原位，把破坏出的洞填住；射线还会命中 `Node_###`，导致后续破坏反查失败。原因是四个源 Cube Prefab 的 `Fragments` 节点上没有任何脚本，16 个预切片只是静态几何。
- 实现：新增 `Assets/Core/Scripts/Environment/VoxelPlatform/Fragments/FragmentBurst.cs`。`OnEnable` 遍历子节点，为带 `MeshCollider` 的预切片添加或复用 `Rigidbody`，按「相对容器中心的外法线 + 向上分量」施加 `VelocityChange`，到达 `lifetime` 后销毁整个碎块分组；编辑模式不参与。
- 挂载：`FragmentBurst` 加入 `Cube_stone`、`Cube_stonebrick`、`Cube_stonebrick_mossy`、`Cube_stonebrick_cracked` 四个 Prefab 的 `Fragments` 节点，该节点保持默认停用。烘焙记录的 `FragmentPrefab` 指向这四个资产，六层平台与共享运行 Prefab 自动继承。
- 验证：`Assets/Core/Scripts/Environment` 的 12 个源文件以 Unity 2022.3.62f3c1 的 `UnityEngine.CoreModule`、`UnityEngine.PhysicsModule` 编译，0 错误 0 警告。四个 Prefab 的 90 个文档锚点与 71 条组件引用一一对应，无重复锚点，脚本均挂在 `Fragments` 节点上。
- 边界：每个破坏方块产生 16 个刚体与凸 MeshCollider，同时活动的碎块数量由 `lifetime` 约束。
- 维护计数：`2/5 → 3/5`。

## 2026-10-19：修复烘焙碎块不可见

- 现象：破坏方块后外表面出现缺口，但看不到碎块。Console 报 `Look rotation viewing vector is zero`，堆栈落在 `VoxelPlatformFragments.ApplyLocalMatrix`。
- 根因：`VoxelArena` 的烘焙数据里 11776 条方块记录有 9880 条的 `FragmentMatrix` 全零。零矩阵让碎块实例的 `localScale` 变成 `(0,0,0)`，`Quaternion.LookRotation` 同时因前向为零报错，碎块被创建却不可见。
- 修复：`VoxelPlatformFragments` 取矩阵前先判退化，任一基向量为零时退回 `block.Matrix`；`ApplyLocalMatrix` 只在基向量不共线时写入旋转。
- 数据现状：`Assets/Core/Prefabs/MinecraftClassic/Platform_Circle_R25.prefab` 的 1976 条记录全部有效，`VoxelArena` 的六层平台保留旧数据，由退化退回逻辑给出正确位置与朝向。
- 验证：`Assets/Core/Scripts/Environment` 的 11 个源文件以 Unity 2022.3.62f3c1 的 `UnityEngine.CoreModule`、`UnityEngine.PhysicsModule` 编译，0 错误 0 警告。
- 维护计数：`1/5 → 2/5`。

## 2026-10-11：记录场景光照与地形图层现状

- 光照：四个场景均无烘焙光照数据，也无反射探针；两个玩法场景各含一组光照探针。环境光模式为 Skybox，`m_AmbientMode: 0`，`InitialScene` 为 `3`。
- 地形：`MultiplayerSampleScene` 与 `MultiplayerSampleScene 1` 各有一个 Terrain，两者引用同一份 `Assets/Core/Terrain/Terrain_0_0_46643ae4-e124-42e3-9349-a7306c6d6a4a.asset`。该 TerrainData 内不含任何外部资源 guid，没有绘制任何 TerrainLayer；项目里唯一的 `NewLayer.terrainlayer` 也未被任何场景或资产引用。
- 植被：9 个草地材质未被任何场景、Prefab 或 TerrainLayer 引用，草地不渲染。6 个树与枝材质使用三渲二着色器。
- 维护计数保持 `0/5`。
