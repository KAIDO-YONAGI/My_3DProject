# 场景与流程

文档 ID：`SCENE-GUIDE`
状态：`Active`
最后核验：`2026-12-01`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

### 维护触发

修改场景列表、场景内容、加载与卸载链路、场景配置资产、单机联机表现切换规则或常驻层音频触发器时更新本文档。经典石材平台与预览场景的分组职责、Prefab 引用、合批设置或显示方式变化时，同步更新本文档与 `../Project/Project_Guide.md`。

## 文档内目录

- [场景列表](#场景列表)
- [加载链路](#加载链路)
- [场景职责](#场景职责)
  - [InitialScene](#initialscene)
  - [PersistentScene](#persistentscene)
  - [MultiplayerSampleScene](#multiplayersamplescene)
  - [MinecraftClassicPreview](#minecraftclassicpreview)
  - [MinecraftClassicPlatform](#minecraftclassicplatform)
- [场景配置资产](#场景配置资产)
- [光照与渲染](#光照与渲染)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

## 场景列表

Build Settings 的启用场景顺序如下：

1. `Assets/Core/Scenes/InitialScene.unity`
2. `Assets/Core/Scenes/PersistentScene.unity`
3. `Assets/Core/Scenes/VoxelArena.unity`
4. `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene.unity`
5. `Assets/Core/Scenes/TestScenes/MultiplayerSampleScene 1.unity`

玩法场景由各自的 `SceneToggler` 触发器切换完整场景组：`MultiplayerSampleScene` 载入 `VoxelArena`，`VoxelArena` 载入 `MultiplayerSampleScene`，`MultiplayerSampleScene 1` 载入 `MultiplayerSampleScene`。改名时同步 `GameSceneSO.sceneName`，编辑器下 `OnValidate` 按 `sceneAsset` 自动纠正。

## 加载链路

```text
InitialScene
  → InitialLoad 注册并加载 PersistentScene
  → SceneChanger 以 Additive 模式加载玩法场景
```

`InitialLoad` 读取 Persistent Scene 配置，向 `PersistentSceneRegistry` 注册常驻场景，再以 Additive 模式加载。`SceneChanger` 负责玩法场景的加载与卸载、过渡动画和玩家落点。

`SceneChanger` 的切换流程分为卸载与加载两段：带过渡的请求先播放淡入，卸载协程等待过渡时长后逐个异步卸载当前内容场景组，再按目标场景组顺序加载，卸载与加载都在黑屏内完成；不带过渡的请求直接卸载。加载完成时播放淡出并广播出生位置；请求位置为零向量时先取目标场景组首个有效场景的 `initialPosition`，出生事件的位置仍为零向量时使用组件配置的初始位置。

`SceneChanger` 从 `SceneManager.sceneLoaded` 通知取得本次加载的实际 `Scene` 实例，按加载顺序保存 SO 与实例的对应关系。卸载使用记录的实例句柄，逐个异步卸载完成后移除对应记录。`GetCurrentScene` 返回实际加载的首个内容场景，`GetCurrentScenes` 返回对应的 SO 列表副本。

Mirror 的 `onlineScene` 为空，在线场景切换不经过 NetworkManager，客户端和服务器使用相同的 Additive 场景结构。场景切换由 `SceneChanger` 与 `SceneToggler` 驱动。

## 场景职责

### InitialScene

构建入口，根对象为 `Bootstrapper`。`InitialLoad` 从场景配置读取常驻场景，注册后以 Additive 模式加载 `PersistentScene`。

### PersistentScene

常驻运行层持有网络管理、角色表现装配、场景切换、时间管理、UI 事件系统与单机开发角色。`InventoryManager` 从 `Assets/Core/SO/Inventory/InventoryInitConfig.asset` 初始化快捷栏。`HotbarCanvas` 显示槽位、选中框和悬停详情。`VoxelPlatformManager` 提供平台运行期调优与碎块层解析，`VoxelPlatformDestruction` 持有本地攻击配置与平台注册表并订阅注册与卸载事件，同步执行查询与结算。源布局采集与平台命中反查使用每个平台的数据。`SceneChanger` 以 Additive 模式加载玩法场景。

场景根为 `Managers` 与 `Canvases` 两组与单机开发角色 `LocalCharacter` 的 Prefab 实例：`Managers` 收纳单例服务、网络管理与 UI 事件系统，`Canvases` 收纳 HUD（准星、血量文本）、快捷栏画布、`TestCanvas` 与 `GameOverCanvas`。

`NetworkCharacterManager` 以 `NetworkClient.isConnected` 判断表现模式：连接尝试期间保留场景中的单机角色和相机，连接完成后收起单机角色，把表现交给 Mirror 创建的网络玩家。单机、联机本地和远程角色使用 `characters` 列表中同一编号的完整角色 Prefab，身份差异由运行时组件启停处理。

`AudioTriggerManager` 与 `ParticleTriggerManager` 订阅同一 `DestructionEventSO`，按世界接触点请求爆炸音效和粒子。常驻层的 `AudioPlayerManager` 和 `ParticlePlayerManager` 各自回收播放器。场景卸载时结束飞行、取消瞄准并清理爆炸表现。

### MultiplayerSampleScene

玩法环境层，提供地形、碰撞、光照与网络出生点。运行视角来自单机角色或本地网络角色。

### MinecraftClassicPreview

`Assets/Core/Scenes/TestScenes/MinecraftClassicPreview.unity` 是经典石材、不规则预切 Cube 与粒子资源的预览入口，使用方向光和预览地面。

| 分组 | 职责 |
|---|---|
| `MaterialSamples` | 通过完整 Cube 展示石头、石砖、苔藓石砖与裂纹石砖 |
| `FractureSamples` | 展开预切碎块，展示不规则形状、外表面与切口材质 |
| `ParticleSamples` | 承载迁入的粒子 Prefab 样本 |

完整方块与碎块样本均引用 `Assets/Core/Prefabs/Voxel/` 中的 Prefab。碎块展开效果通过场景实例覆盖切换 `Intact`、`Fragments` 的显示状态，并调整碎块局部位置；Prefab 资产保存装配状态。

纹理、材质与预切模型位于 `Assets/Materials/Models/MinecraftClassic/`，粒子资源位于 `Assets/Materials/Particles/`。资源来源、Cube 层级、材质映射和 Blender 制作入口见 `../Project/Project_Guide.md` 的“经典石材与不规则预切资源”。

### MinecraftClassicPlatform

`Assets/Core/Scenes/VoxelArena.unity` 展示随机混铺经典石材的六层圆形平台，包含独立相机与方向光。出生点附近放置 `Assets/Core/Prefabs/GamePlay/Inventory/BarrelLoot.prefab` 油桶拾取物，本地玩家进入触发体后物品进入快捷栏。六层平台作为独立根对象保存，各层保存自身的方块布局、烘焙外表面和分块碰撞，外沿呈现方块轮廓。

`AttackRangeLoot` 场景节点下放置乘算和加算样本，对应预制体位于 `Assets/Core/Prefabs/GamePlay/Inventory/AttackRange/`。本地玩家拾取后道具进入快捷栏，使用时修改范围倍率。普通攻击按结算时的倍率计算水平半径，油桶使用投出时的倍率。

油桶从上方、下方或侧面接触平台时，`DestroyFromContact` 通过 `TryGetContactBlock` 解析方块键。其他实体接触只触发表现。观察端按命中包中的平台编号与方块键调用 `DestroyAtKey`。

`Platforms` 父节点上的 `VoxelPlatformRegister` 集中保存六个平台的 `VoxelPlatformRenderer` 引用和跨客户端一致的整数 ID，并在所属场景加载完成后通过 `PlatformRegisterEventSO` 发布平台、ID 和 Unity `Scene`。常驻场景中的 `VoxelPlatformDestruction` 订阅注册与场景卸载事件，维护按场景句柄记录的运行时表，并在场景卸载时注销该场景的平台。平台根节点的 `VoxelPlatformRenderer` 保存轻量方块数据，每个平台的 `VoxelPlatformRuntime` 独立持有方块表、索引、重建器与碎块池；`CombinedSurface` 显示编辑器预先合并并剔除紧邻面的网格，`CombinedCollision` 使用分块 MeshCollider。攻击通过 `VoxelPlatformDestruction` 同步结算：`DestroyFromAimWithRangeMultiplier` 使用本地攻击配置与玩家倍率，`DestroyFromAim` 使用基础半径，`DestroyAt` 接收平台根节点局部的破坏中心与显式世界半径，`DestroyFromRay` 接收显式射线参数与世界半径。入口内部筛选最近有效合并碰撞命中并解析命中方块；破坏结算以命中方块的世界中心为圆心，真实命中点单独保留给表现，两个位置分别以平台局部坐标随结果返回。破坏按世界 XZ 水平半径筛选跨高度的方块，并按邻接世界 chunk 列扩展候选。破坏时在当前平台的 `FragmentsRuntime` 下从纯碎块 Prefab 实例池取得或扩容碎块实例，并局部更新外表面和碰撞。碎块按方块记录里的碎块矩阵摆位，该矩阵退化时退回方块自身的网格矩阵。碎块由 `Fragments` 节点上的 `FragmentBurst` 驱动：节点启用时为每个预切片添加或复用刚体，暂时关闭预切片碰撞使其从原方块体积里飞出，脱离窗口结束后恢复碰撞，寿命结束时把实例交还平台停用入池；恢复方块时同样归还实例并恢复完整方块数据。各层独立管理运行状态，停用再启用时加载各自的烘焙布局。

第一层的中央平台由 `CenterDisk` 收纳独立 Cube，保留各块的源 Prefab 引用、完整网格、BoxCollider 与预切碎块层级，可在场景中直接选择、移动和重排。`CenterDisk` 上的 `VoxelPlatformBakeExclusion` 标记使其子节点保持独立编辑与交互，第一层的合并外表面与碰撞负责外围区域，其他层使用各自的完整烘焙布局。

中央区域通过 Cube 根节点进行整块变换、复制和删除，保存场景即可保留编辑结果。排除范围由标记所在层级决定，方块移出原圆盘范围后仍按祖先标记保持独立。整层平台的移动与旋转作用在平台根节点上，使方块数据、合并视觉、碰撞与独立区域保持共同坐标关系。

编辑用平台中的 `CenterDisk`、`OuterDisk` 保留源 Cube 层级。场景烘焙转换把参与合并的布局保存为方块数据、合并表面与合并碰撞，清理对应源方块与空分组，排除区域保留源层级。各层的完整源布局由对应编辑用资源保存，逐块修改烘焙区域时，在现有平台根节点下补齐完整合并源布局再生成结果。第一层重新生成外围时保留现有中央独立方块，其他层使用各自的完整合并源布局。每次烘焙整体替换该层合并数据，公共运行用 Prefab 与独立场景烘焙结果分别更新。

编辑用与运行用平台资产、代码职责和破坏接口见 `../Project/Project_Guide.md` 的“圆形平台资源”。本地攻击射线参数集中在常驻层 `Managers` 下的 `VoxelPlatformDestruction`，平台刷新、碎块层与对象池配置集中在 `VoxelPlatformManager`；显式破坏接口使用请求传入的参数。运行期配置不写入烘焙数据，调整不需要重烤平台。

## 场景配置资产

`Assets/Core/SO/Scenes/` 保存 `GameSceneSO` 资产，字段为 `ID`、`sceneAsset`、`sceneName`、`sceneType` 和 `initialPosition`。场景切换使用的事件通道资产位于 `Assets/Core/SO/Events/`。

- `ID` 在字段为空时由 `OnValidate` 生成，作为序列化字段保存在 SO 资产中。切换器使用 SO 引用关联实际加载的场景实例。
- `sceneName` 是运行时实际加载的场景名，编辑器下由 `sceneAsset` 自动同步。

## 光照与渲染

工程不依赖烘焙光照，明暗由实时方向光与实时阴影决定。着色器的间接光取 `SampleSH(0)` 平均环境色，并由 `_IndirectLightMinColor` 兜底，避免没有烘焙探针时角色全黑。

地形出画需要把 TerrainLayer 画到地形上，入口为 Terrain → Paint Texture / Paint Details。草地材质的风动画模板位于 `Assets/Materials/ForestMaterials/grass/Materials/Toon/`，TerrainLayer 指向该目录即可启用风动画。

