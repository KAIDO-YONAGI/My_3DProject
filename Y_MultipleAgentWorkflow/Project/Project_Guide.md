# Unity 工程与资产

文档 ID：`PROJECT-GUIDE`
状态：`Active`
最后核验：`2026-12-14`

## 维护规则

本文件对应的实现、约束或规则发生变化时，按已核验事实更新相关章节，证据记录在[开发日志](DeveloperLog.md)。修改小标题时同步文档内目录；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

### 维护触发

修改 Unity 或包版本、渲染管线、着色器、资产目录布局、Addressables 配置目录与分组、Player Settings、Prefab 组件组成、角色列表或移动配置时更新本文档。共用动画 Controller、角色覆盖资产、Prefab 动画绑定、角色 FBX 导入、Humanoid Avatar 映射或模型 GUID 引用变化时，同时维护本文档与 `../Character/Character_Guide.md`。场景内容归 `../Scene/Scene_Guide.md`，Mirror 与 KCP 参数归 `Mirror_KCP_Config.md`。

经典石材来源、Blender 制作入口、预切 Cube 层级、圆形平台分组与合批方式、材质映射或粒子渲染依赖变化时更新本文档；平台与资源预览场景的引用与分组变化时，同时维护 `../Scene/Scene_Guide.md`。

## 文档内目录

- [渲染管线](#渲染管线)
- [版本与依赖](#版本与依赖)
- [资产目录布局](#资产目录布局)
- [经典石材与不规则预切资源](#经典石材与不规则预切资源)
  - [Cube 层级与材质映射](#cube-层级与材质映射)
  - [圆形平台资源](#圆形平台资源)
  - [Blender 制作入口](#blender-制作入口)
  - [粒子表现资源](#粒子表现资源)
- [爆炸特效与音效导入](#爆炸特效与音效导入)
- [音效播放与回收](#音效播放与回收)
- [Addressables](#addressables)
- [Lua 开发环境](#lua-开发环境)
- [Player Settings 与输入](#player-settings-与输入)
- [NetworkManager 对象](#networkmanager-对象)
- [NetworkPlayer Prefab](#networkplayer-prefab)
- [角色表现资源](#角色表现资源)
  - [角色动画 Controller](#角色动画-controller)
  - [华丽飞踢模型与 Avatar 导入](#华丽飞踢模型与-avatar-导入)
  - [学园之星裙摆 Prefab 配置](#学园之星裙摆-prefab-配置)
- [Inspector 配置提示](#inspector-配置提示)
- [验证覆盖](#验证覆盖)

先读目录，再按任务读取相关章节，避免整份指南载入上下文。

## 渲染管线

工程使用 **URP 14.0.12**，并实装基于 `UnityURPToonLitShaderExample` 改造的三渲二着色器，上游许可为 MIT。

- 管线依赖：`Packages/manifest.json` 声明 `com.unity.render-pipelines.universal`，并带入同版本的 `com.unity.render-pipelines.core`、`com.unity.shadergraph` 与 `com.unity.render-pipelines.universal-config`。
- 编译隔离：编辑器工具放在 `Assets/Plugins/Toon/ToonEditor/`，带程序集定义 `Core.Toon.Editor.asmdef`，用 `versionDefines` 探测 URP 版本并映射条件宏。URP 版本达标时宏自动定义，不需要手工步骤；URP 缺失或版本不够时宏不定义，`UrpAssetSetup.cs` 里引用 `UnityEngine.Rendering.Universal` 的代码被 `#if` 排除。
- 管线资产：`Assets/Rendering/URP_Toon_PC.asset` 与 `URP_Toon_Renderer.asset`，绑定到 `GraphicsSettings` 与全部质量档位。
- 着色器：`Assets/Plugins/Toon/ToonLit.shader`，着色器名 `My_3DProject/Toon/ToonLit (NiloCat URP)`，含 ForwardLit、Outline、ShadowCaster、DepthOnly、DepthNormalsOnly 五个 Pass。Editor 下 `Shader.passCount` 报告为 `1`，判定 Pass 数量以源码为准。
- 编辑器工具菜单为 `My_3DProject/三渲二/`，含创建管线资产、批量材质转换、生成草地风动画材质三项。三个工具均幂等，可重复执行。
- 调参说明见 `Assets/Plugins/Toon/TOON_MIGRATION.md`；上游来源与 MIT 许可见同目录 `THIRD_PARTY_NOTICES.md`。

判定材质使用哪个着色器时，一律读 Unity 报告的 `shader.name`，不按材质文件里的 `fileID` 反查，两者对应关系容易记错。项目代码不使用 `OnRenderImage`、`Graphics.Blit`、`CommandBuffer` 这类管线相关 API。

## 版本与依赖

- Unity 编辑器：`2022.3.62f3`。
- Mirror：`96.11.2`。
- **URP：`14.0.12`**。
- Addressables：`1.22.3`。
- xLua：官方标签 `2.1.16_android_16kb`，提交 `cc2bfc0d79018c4a274b4fe2ff346c57586eefc1`，Windows x64 原生库运行 Lua 5.3。
- Input System：`1.14.2`。
- Terrain Tools：`5.0.6`。
- TextMeshPro：`3.0.7`。
- Timeline：`1.7.7`。
- UGUI：`1.0.0`。
- Visual Scripting：`1.9.4`。
- Unity MCP：Git 依赖的 `main` 分支。

## 资产目录布局

顶层 `Assets/` 目录：

| 目录 | 内容 |
|---|---|
| `Core/` | 项目自有场景、Prefab、脚本、动画、输入、事件资产与道具模型材质 |
| `Editor/` | 平台烘焙与角色视觉的编辑器工具 |
| `Materials/` | 模型导入资源、地形数据、经典石材、道具、粒子与音效素材 |
| `Plugins/` | 第三方插件与随插件分发的着色器、运行库 |
| `Rendering/` | URP 管线与 Renderer 资产 |
| `Tests/` | EditMode 与 PlayMode 测试程序集 |

- `Assets/Plugins/` 收纳 `Mirror/`、`ParrelSync/`、`TextMesh Pro/`、`AddressableAssetsData/`、`DynamicBone/`、`Toon/`、`XLua/` 与 `x86_64/`。Mirror 的脚本模板位于 `Assets/Plugins/Mirror/MirrorScriptTemplates/`。
- 自写代码包括 `Assets/Plugins/Toon/` 的三渲二着色器、调参说明与 `ToonEditor/` 下的管线与材质迁移工具。
- 场景与 UI 框架代码按功能域并入 `Assets/Core/Scripts/`：场景加载链路位于 `Scene/`，画布管理器与焦点栈位于 `UI/`，事件通道与数据类型位于 `SO/` 的功能域子目录，音频位于 `Audio/`，单例基类与通用枚举位于 `Common/`。
- `Assets/Core/Scripts/Gameplay/Inventory/` 中的 `Loot` 负责生成锁定、本地玩家过滤、拾取和回收。`InventoryManager` 从 `Assets/Core/SO/Inventory/InventoryInitConfig.asset` 初始化快捷栏，收到 `LootEventSO` 请求后优先补齐同类堆叠，再填空槽，余量留在场景。`InventoryChangedEvent.asset` 通知视图刷新。
- `InventorySlot.prefab` 左上显示键号，右下显示堆叠数量，选中时显示红框。键盘数字键与槽位左键共用 `UseSlot`，右键丢弃。`InventoryCanvasView` 按悬停延迟显示 `ItemTooltip`，详情与使用入口按 `ItemSO.attributes` 的顺序筛选有效属性。即时道具经 `StatsManager` 结算，持续时间控制生命上限、速度和伤害增益的还原。
- `ThrowableLoot` 继承 `Loot`，油桶引用 `BarrelItem.asset`。`ThrowableItemSO` 提供最大同高射程、重力、出手偏移、纵轴转速、基础半径、寿命、模型、轨迹材质和攻击类型。选中时显示轨迹，投出成功时消耗一个，取消瞄准保留数量。飞行和命中见 `../Character/Character_Guide.md` 的准心交互章节。
- 掉落物预制体分为通用预制体与专用预制体：`Assets/Core/Prefabs/GamePlay/Inventory/Loot.prefab` 为通用掉落物，根节点挂 `Loot` 组件、kinematic 刚体与 isTrigger CapsuleCollider，子物体 `Sprite` 在生成时显示道具图标，`InventoryManager` 的 `lootPrefab` 引用它；`BarrelLoot.prefab` 为油桶专用掉落物，在同一根结构上装配油桶模型（`ExplosiveBarrel` 材质）并配置油桶道具与数量。常驻场景 `PersistentScene` 的 `Managers` 下挂 `InventoryManager`，`HUD` 下挂内嵌的快捷栏画布 `HotbarCanvas`，`VoxelArena` 出生点附近放置 3 个 `BarrelLoot` 实例。
- 分层状态机框架位于 `Assets/Core/Scripts/Character/StateMachine/`，带运行时程序集 `Core.FrameWork.StateMachine`，纯 C#、不依赖 `UnityEngine`，`autoReferenced: true`。它是工程内唯一的运行时自建程序集：预定义程序集 `Assembly-CSharp` 自动引用它，业务代码可直接引用其中的类型；测试程序集必须在自己配置的 `references` 中显式列出，`Core.EditorTests` 已加入该引用。
- 程序集定义文件不能引用预定义程序集 `Assembly-CSharp`，`Assets/Tests/Editor/` 下多数测试因此通过 `Type.GetType("..., Assembly-CSharp")` 反射访问运行时代码。运行时代码需要被测试直接引用与继承时，把它从 `Assembly-CSharp` 移入自带 asmdef 的程序集。
- 地形植被与地表贴图素材位于 `Assets/Materials/ForestMaterials/`。
- `Assets/Materials/Models/MinecraftClassic/` 保存经典石材与 Blender 预切模型，粒子资源位于 `Assets/Materials/Particles/`，方块 Prefab 位于 `Assets/Core/Prefabs/Voxel/`，结构见本文“经典石材与不规则预切资源”。
- 角色脚本位于 `Assets/Core/Scripts/Character/` 下的 `Animation/`、`Input/`、`Interactions/`、`Movement/`、`Movement/States/`、`Presentation/`、`StateMachine/`、`Stats/`；`PlayerCharacterController`、`PlayerSpawnPointReceiver` 与 `GameplayModule` 直接位于 `Character/` 根层，`CharacterMovementSettings` 位于 `Movement/`，角色覆盖资产位于 `Assets/Core/Animations/Characters/`。
- 网络管理与同步脚本位于 `Assets/Core/Scripts/Networking/`，按 `Connection/`、`Sync/`、`CharacterPresentation/` 分目录。
- 全局音频由 `Assets/Core/Scripts/Audio/` 的 `AudioPlayerManager`、`AudioPlayer` 与 `AudioConfigSO` 组成，配置资产位于 `Assets/Core/SO/Audio/`，音效与背景音乐素材位于 `Assets/Materials/SFX/`。
- 测试程序集位于 `Assets/Tests/`：`Editor/` 为 `Core.EditorTests`，`PlayMode/Camera/` 为 `Core.Camera.PlayModeTests`，`PlayMode/Networking/` 为 `Core.Networking.PlayModeTests`，`PlayMode/Scene/` 为 `Core.Scene.PlayModeTests`。移动或重命名测试脚本时必须连同 `.meta` 一起移动。

`Assets/Core/Prefabs/GamePlay/Inventory/AttackRange/` 保存乘算和加算两组立体字。各预制体的 `Loot` 引用 `Assets/Core/SO/Inventory/AttackRange/` 中的独立 `ItemSO`。`LootPresentation` 使字面朝向本地相机并轻微浮动。使用道具时按 `RangeMultiply` 或 `RangeAdd` 修改本机玩家当前范围倍率。

Blender 源文件与生成脚本位于 `Tools/RangeLoot/`，FBX 位于 `Assets/Core/Models/RangeLoot/`，材质位于 `Assets/Core/Materials/RangeLoot/`。菜单 `Tools/Inventory/Build Range Loot` 调用 `RangeLootAssetBuilder.Build`，读取 `Tools/RangeLoot/models.json`，从现有预制体渲染透明图标，写入道具属性并绑定拾取事件。`NetworkPlayer` 内嵌 `NetworkGamePlayModule` 上的 `EnemyFootTracker` 以红色三角形标记高于本机玩家的远程角色脚底，显示条件由本地相机视口与双方高度决定，材质使用 `Assets/Core/Shaders/EnemyTrackingArrow.shader`。

## 经典石材与不规则预切资源

`Assets/Materials/Models/MinecraftClassic/Textures/` 保存 Mojang 官方 Minecraft Java Edition 1.12.2 客户端中的经典石材纹理，`Materials/` 保存引用这些纹理的 URP Lit 材质。纹理来源、客户端校验信息与包内路径见 `Assets/Materials/Models/MinecraftClassic/README.md`，纹理导入设置以各 PNG 的导入器为准。

| 纹理与材质名 | 方块 |
|---|---|
| `stone` | 石头 |
| `stonebrick` | 石砖 |
| `stonebrick_mossy` | 苔藓石砖 |
| `stonebrick_cracked` | 裂纹石砖 |

### Cube 层级与材质映射

`Assets/Materials/Models/MinecraftClassic/Models/Cube_FractureTemplate.fbx` 是共享的不规则预切模型。`Assets/Core/Prefabs/Voxel/` 中的 `Cube_` Prefab 分别引用各石材材质，使用相同的层级职责：

```text
Cube_<材质名>
  Intact
  Fragments
    Node_###
```

`Intact` 承载完整方块的网格、渲染器与 BoxCollider。`Fragments` 承载封闭的凸多面体碎块，每个 `Node_###` 有独立网格、渲染器和凸 MeshCollider。Cube 根节点保留方块容器身份，碎块名提供容器内的稳定标识，局部位置保存装配关系，碎块原点位于各自的体积质心。

碎块由 Blender 官方 Cell Fracture 扩展的 Voronoi 单元算法生成，装配后共同填满原始 Cube。外表面保留完整 Cube 的 UV，切口使用石头材质。FBX 的材质槽顺序随节点变化，Prefab 材质映射按源材质名识别：`stonebrick` 对应当前方块的外表面材质，`stone` 对应切口材质。

同目录的 `Fragments_<材质名>.prefab` 与每个 `Cube_<材质名>` 配对，沿用 Cube 容器根节点、嵌套 `Fragments` 节点与各材质覆盖，去掉 `Intact` 及其渲染与碰撞组件。平台烘焙记录引用纯碎块 Prefab，破坏时不再实例化完整方块部分。

### 圆形平台资源

`Assets/Core/Prefabs/Voxel/Platform_Circle_R25_Authoring.prefab` 保存编辑用平台，由四种 `Cube_` Prefab 随机混铺组成。根节点下的 `CenterDisk` 收纳中心圆盘内的方块，`OuterDisk` 收纳外围方块。`Cube_X_<x>_Z_<z>` 名称保存网格坐标，各 Cube 保留 `Intact`、`Fragments` 与 `Node_###` 层级和嵌套 Prefab 引用。

`Platform_Circle_R25.prefab` 是运行用平台。根节点的 `VoxelPlatformRenderer` 组件保存方块位置、变换、材质、共享网格和纯碎块 Prefab 引用，并保存 `CombinedSurface`、`CombinedCollision` 与 `FragmentsRuntime` 三个节点的引用；组件实现 `ISerializationCallbackReceiver`，序列化前把当前节点引用回写到这三个字段。`CombinedSurface` 承载烘焙外表面，`CombinedCollision` 承载分块非凸 MeshCollider，`FragmentsRuntime` 承载运行期碎块实例。完整方块由轻量数据表示，运行版层级由合并视觉与合并碰撞组成，碎块在破坏时从实例池取得，池空时实例化扩容。

平台入口位于 `Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs`，承担生命周期、序列化回写和公开接口。同目录的 `VoxelPlatformResources` 持有平台根节点与视觉、碰撞、碎块三个生成节点，按需创建缺少的节点，并按播放状态销毁运行时对象，自身不持有平台组件。`VoxelPlatformRuntime` 接收资源对象与烘焙数据，持有方块表、网格构建器、碎块池与破坏筛选，直接完成命中方块解析和批量破坏。常驻 `VoxelPlatformManager` 提供运行期调优参数与碎块层解析；`Destruction/VoxelPlatformDestruction.cs` 持有本地攻击配置，订阅注册与场景卸载事件，并持有跨场景平台注册表、同步执行查询与结算。常驻组件挂在 `PersistentScene` 的 `Managers` 节点下，运行期配置不写入烘焙记录。协作类采用普通类组合，接收显式依赖而不持有平台组件：网格构建器、碰撞构建器与碎块池接收资源对象，源同步与命中筛选接收平台根节点，烘焙入口接收平台组件与成功采集的源对象名单。协作类按功能归入 `Assets/Core/Scripts/VoxelPlatform/` 的子目录：

| 子目录 | 职责 |
|---|---|
| `Data/` | 方块与烘焙记录、分块方块表、位置查找与遮挡占据索引 |
| `Rendering/` | 单位方块判定、邻面掩码、网格变体、视觉合并、受影响分块归并与合并数组复用 |
| `Collision/` | 分块碰撞生成、碰撞网格生命周期与 Collider 分块索引 |
| `Fragments/` | 碎块实例池、容器变换与碎块物理表现 |
| `Baking/` | 源布局采集与启停同步、纯碎块 Prefab 解析、烘焙排除标记 |
| `Baking/Editor/` | 烘焙编排、上一轮烘焙子对象复用、编辑器菜单入口、资产写入与源层级剥离 |
| `Destruction/` | 本地攻击配置、平台注册、射线与区域查询、破坏候选筛选及区域触发器 |

`Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs` 保存编辑器生成的分块网格与平台资源。邻接判断使用平台局部空间中的实际中心与朝向，对齐且紧邻的完整单位方块互相剔除接触面，高度差与方块间隙保留外露面。分块尺度与位置精度以 `VoxelPlatformGeometry` 源码为准，属于烘焙数据的组成部分，改动需要重烤。视觉按分块、按材质合并，碰撞按分块合并完整方块网格。烘焙网格保存在 `Assets/Materials/Models/MinecraftClassic/Generated/`，启用平台时直接复用。

`Baking/Editor/` 是编辑器程序集：烘焙编排、子对象复用与菜单入口只在此编译，运行程序集保留方块记录、分块记录与源同步，只负责保存和加载烘焙结果。烘焙入口为 `VoxelPlatformBaking.Bake(renderer, sourceObjects)`，回写组件节点引用由 `VoxelPlatformRenderer.CaptureResourceRoots` 完成。

在平台组件的菜单中执行 `Bake Platform Surface`，由编辑用 Prefab 生成运行用 Prefab。编辑入口通过 `VoxelPlatformBaking.Bake` 在一次烘焙中收集成功采集的源对象，剥离与清理只作用于该名单。场景内编辑完成的平台使用 `My_3DProject/Platform/Bake Active Scene Surfaces` 生成独立烘焙数据，平台外层 Prefab 实例在转换时解包，各层场景布局独立保存。参与烘焙的方块转换为方块数据、合并外表面与分块碰撞对象。

`VoxelPlatform/Baking/VoxelPlatformBakeExclusion.cs` 提供区域标记，标记节点的全部子节点保留独立 Renderer、Collider 和源方块层级。源几何收集、邻面遮挡与烘焙清理共同跳过该区域。`HasBakeSources` 使用与采集相同的网格、材质、光照和排除条件；保留源对象全部不参与合并时，场景批量烘焙跳过平台，运行状态继续加载已有烘焙数据。烘焙清理以成功采集的源对象为范围，不符合网格、材质或光照约定的对象保留自身层级。共用容器包含其他几何、其他 Renderer 或排除节点时，容器保留，仅删除成功采集的源对象。独立区域的破坏和碰撞由各 Cube 的交互脚本负责，烘焙破坏接口管理参与合并的方块。

平台采用独立区域直接编辑与合并区域源布局编辑两种流程。独立区域通过 Cube 容器调整完整块和碎块的共同变换，编辑结果保存到场景或所属编辑用资源。烘焙区域的逐块修改作用于该区域对应的完整源布局，再生成运行数据。每次烘焙整体替换该平台的方块与分块记录，输入包含全部需要合并的源方块；排除区域按层级标记保留自身对象。

Prefab 烘焙读取已保存的配对编辑用资源，输出运行用资源并保留编辑用源布局。场景烘焙直接转换场景实例，各层源布局通过各自的编辑用资源保存，转换结果拥有独立的场景烘焙数据。重新编辑场景烘焙区域时，在原平台根节点下补齐对应的完整合并源布局后生成结果；独立区域沿用其场景编辑内容。公共运行用 Prefab 与独立场景平台分别通过各自的烘焙入口更新。

`VoxelPlatformRenderer.SetBlockActive(Vector3 localPosition, bool active)` 使用平台局部方块中心坐标统一执行单块破坏与恢复。本地准心攻击通过 `VoxelPlatformDestruction.RequiredInstance.DestroyFromAimWithRangeMultiplier` 读取组件配置与玩家范围倍率，以相机位置与朝向构造射线，检测距离为角色根节点到相机的距离加上配置的攻击距离，水平破坏半径为基础半径乘以玩家倍率。内部过滤角色层级和碎块层，选出最近的有效平台命中，并按 Collider 索引定位碰撞 chunk 后解析出方块位置键。攻击查询不遍历平台全量方块，破坏以位置键换算的中心为圆心，真实命中点独立用于表现；命中点的平台局部位置、位置键与平台登记 ID 随结果返回。

显式参数入口 `DestroyAt(Vector3 platformLocalPosition, float radius, int platformId)` 按平台局部位置、世界半径与平台登记 ID 结算单个平台，内部先把局部位置转成世界破坏中心；`DestroyAtKey(Vector3Int platformLocalBlockKey, float radius, int platformId)` 按方块位置键结算，网络请求使用它；`DestroyFromRay(Ray ray, float maxDistance, int layerMask, Transform ignoredRoot, float radius)` 按传入的射线参数检测最近有效命中后结算。两个入口都使用调用方传入的半径，网络请求按载荷半径复算。各攻击入口均同步返回 `AttackResult`，包含可空世界命中点、命中方块世界中心、命中点平台局部位置、命中方块位置键、平台 ID、实际半径与破坏数量；位置入口使用给定局部位置，Ray 未命中时命中点为空、平台 ID 为零。攻击半径是世界单位的水平 XZ 圆，不限制高度；每个平台按世界水平 chunk 列索引从中心邻接列向外扩展，只检查与圆相交的列，并按方块中心水平距离精确筛选。一次结算每个候选方块最多处理一次，受影响的视觉与碰撞分块统一重建。

`VoxelPlatformDestruction` 是常驻场景上的单例入口，订阅 `PlatformRegisterEventSO` 与场景卸载事件，并管理跨场景平台注册表。平台所属场景中的 `VoxelPlatformRegister` 在场景加载完成后逐项发布平台组件、网络 ID 与所属场景，注册表按场景句柄记录并在场景卸载时移除该场景的平台；重复 ID 在注册时拒绝，同一平台再次注册时更新原记录。该 ID 是对外通信的平台标识，客户端与服务器必须一致。组件持有区域查询缓冲，单次命中查找取得平台及其 ID，逐平台结算由对应 `VoxelPlatformRuntime` 承担。`DestroyInRegions(...)` 是独立区域触发器使用的 Collider 体积入口，只结算与标记体积重叠的登记平台。

`ArenaStartTrigger` 是触发器驱动的开局入口：挂在带触发器碰撞体的物体上，玩家进入触发器时累计区内玩家数，达到 `NetworkManager.singleton.numPlayers` 时广播开局事件，随后放开平台刚体、开启围栏，并把标记碰撞体交给 `DestroyInRegions` 同步完成破坏。`regions` 留空时用子物体上的碰撞体，`collisionDuration` 传给区域结算，`oneShot` 打开时区域破坏只结算一次。触发器要与静态平台产生物理事件，触发器自身或进入它的物体上需要有 Rigidbody。

触发器在 `OnTriggerEnter` 内先广播 `gameStartEventSO`，再调用 `SetInitPlatform()` 结算区域破坏，订阅方在平台状态改变前收到通知；字段留空时只做区域结算。`Assets/Core/Scenes/VoxelArena.unity` 的 `GameStartTrigger` 引用 `Assets/Core/SO/Events/GameStartEvent.asset`。

破坏从纯碎块 Prefab 取得碎块实例：实例按来源 Prefab 分池，池空时实例化扩容，按 Cube 容器变换放置后启用 `Fragments`；恢复方块、寿命结束与平台清理都归还实例，平台停用销毁整池。碎块保留封闭网格、独立渲染器与凸 MeshCollider。碎块实例整体位于碎块层，层名由常驻层的 `VoxelPlatformManager` 提供，破坏检测按解析出的层掩码排除这些碰撞体；工程里没有该层时碎块保持原有层。碎块表现脚本挂在碎块 Prefab 的 `Fragments` 节点，通过 `OnEnable` 接管已就位的碎块，负责刚体分组、受力和寿命；指定 `collisionDuration` 时碎块生成即有碰撞并在到期后关闭，未指定时按 `escapeTime` 先关闭再恢复；寿命结束通过平台绑定的回收入口交还实例，复用时按首次记录复位预切片姿态与刚体状态。组件停用时清理临时网格并销毁碎块池，再次启用时恢复烘焙状态。源对象编辑流程通过 `Rebuild()` 收集完整方块，运行时状态通过 `RefreshChangedBlocks()` 刷新显示状态与变换；运行用平台的 `Rebuild()` 复用烘焙数据。

本地攻击距离、命中层与破坏半径集中序列化在常驻 `VoxelPlatformDestruction` 上，由准心入口逐次读取。`DestroyFromAimWithRangeMultiplier` 接收玩家倍率缩放水平破坏半径，`DestroyFromAim` 使用基础半径，`DestroyFromRay` 按调用方传入的参数执行一次射线查询。源对象刷新间隔、碎块层名、对象池容量与合并缓冲容量由 `VoxelPlatformManager` 配置，对象池与合并缓冲的容量在构建器创建时读取。这些配置不写入烘焙数据，调整不需要重烤。`Baking/VoxelPlatformSourceSync` 直接采集源对象并登记方块表，同时维护源启停同步与渲染状态恢复。源布局采集和平台命中反查直接使用所属平台的数据，编辑器烘焙与 EditMode 测试不加载常驻层时，资源配置使用默认参数。

平台场景入口为 `Assets/Core/Scenes/VoxelArena.unity`，场景职责见 `../Scene/Scene_Guide.md`。平台范围与方块配置以 Prefab 为准。

### Blender 制作入口

本机 Blender 源文件为 `C:/Users/12248/.codex/tools/blender-platform-setup/MinecraftClassic.blend`，包含材质样块、装配状态的切分模板与展开的碎块预览。同目录 `build_samples.py` 调用 Cell Fracture 算法、生成网格并导出共享 FBX，切分参数与导出设置以该脚本为准。

Blender 启用 `BlenderMCP` 与 `Cell Fracture`，交互使用 `Industry_Compatible` 键位。BlenderMCP 提供编辑器控制接口，Cell Fracture 提供不规则单元切分能力。

### 粒子表现资源

`Assets/Materials/Particles/Prefabs/` 保存从 `D:/Unity/Projects/GameJam2607/Assets/Prefabs/Particles/` 迁入的 `HurtParticle`、`IceParticle`、`LuoDi`、`RunParticle` 与 `ShootingParticle`。发射、颜色、形状和运动行为由各 Prefab 内的 ParticleSystem 配置承载。

`Assets/Materials/Particles/Materials/` 中的 `Particle`、`Trails` 与 `Ground Particles` 使用 `Universal Render Pipeline/Particles/Unlit`。受击与拖尾材质引用 URP 默认粒子贴图，地面粒子材质使用白色贴图。预览入口及样本分组职责见 `../Scene/Scene_Guide.md` 的 `MinecraftClassicPreview`。

## 爆炸特效与音效导入

`ParticleTriggerManager` 和 `AudioTriggerManager` 订阅 `DestructionEventSO`。粒子只对 `BarrelExplosion` 按 `WorldHitPoint` 请求爆炸表现；音频对 `BarrelExplosion` 请求爆炸音效，对普通攻击的 `Explosion` 请求岩石碎裂音效。`ParticleEventSO` 将请求交给 `ParticlePlayerManager`，它按 `Assets/Core/SO/ParticleConfig.asset` 分类型预热和扩容。`ParticlePlayer` 等全部子粒子播放结束后归还实例。空间音效独立归还音频池。场景卸载时两个池分别清理活动的爆炸实例。

| 资产 | 位置 | 职责 |
|---|---|---|
| Blender 源文件 | `Tools/Explosion/Explosion.blend` | 内嵌透明图集，提供逐帧预览 |
| 图集与材质 | `Assets/Materials/Particles/Explosion/` | 存放 Unity 使用的透明 PNG 和 URP 粒子材质 |
| 音效 | `Assets/Materials/SFX/Explosion.wav` | 存放供 3D AudioSource 使用的单声道 PCM |

素材为 CC0 1.0。视觉选用 Sinestesia 的 `explosion 2.png`，来源为 [2D Explosion Animations - Frame by Frame](https://opengameart.org/content/2d-explosion-animations-frame-by-frame)。音效选用 Iwan Gabovitch（qubodup）的 `synthetic_explosion_1.flac`，来源为 [Synthesized explosion](https://opengameart.org/content/synthesized-explosion)。

1. 在 Blender 中打开 `Explosion.blend`，通过相机和时间轴确认开头、峰值与尾帧。导入同类素材时，将透明 PNG 载入 Image Texture，根据图集网格校对从左到右、从上到下的帧顺序。将图集打包进 `.blend`，通过 `File > External Data > Unpack Resources` 导出原分辨率 PNG，并放入 `Assets/Materials/Particles/<效果名>/`。
2. 在 Unity 的 Texture Import Settings 中保留输入 Alpha，将 Max Size 设为图集原尺寸，并在预览里检查实际导入尺寸。复制项目的透明 URP 粒子材质，将 Base Map 指向图集。在 Particle System 的 Texture Sheet Animation 中配置网格，按源帧顺序取样，通过 Frame over Time 略过开头空帧并限制在尾帧内。
3. 将音源转换为单声道 PCM WAV，保留源采样率并放入 `Assets/Materials/SFX/<效果名>/`，按 `AudioType` 登记到 `AudioConfig.asset`。
4. 将单次发射的粒子预制体保存到 `Assets/Core/Prefabs/GamePlay/Effects/` 并登记到 `ParticleConfig.asset`。`Explosion.prefab` 关闭自动播放和自动销毁，由播放器控制生命周期。

## 音效播放与回收

`AudioPlayerManager.PlaySfx(AudioType audioType, Vector3? worldPosition = null)` 从 `AudioConfigSO` 选取片段，再交给 `AudioPlayer` 播放。`AudioType` 当前包含 `None`、`Jump`、`Run`、`Hurt`、`PickUp`、`RockBroken`、`BarrelExplosion` 与 `LoadScene`，与配置表的 `type` 取值一一对应。省略坐标时使用 2D 音效；传入世界坐标时将音源放到该位置，使用 3D 音效。传入角色的 `transform.position` 表示调用时的角色位置。

`SFXEntry.playbackMode` 决定同类型多片段的选取方式：`Random` 按权重随机取一条，`Sequential` 按 `items` 数组顺序循环并忽略权重。`AudioPlayerManager` 按 `AudioType` 维护顺序游标，`Run` 使用顺序模式。

每个 `AudioPlayer` 管理一个带 `AudioSource` 的场景 GameObject，预热与按需创建的对象统一位于 `AudioPlayerManager` 节点下。每次播放都重新设置位置与 `spatialBlend`，同一实例可以交替承载 2D 与 3D 音效。播放结束或主动停止时，管理器停用对象并将其归还空闲队列；重复停止保持每个实例只入队一次。音效池上限 `maxAudioPlayerCount` 为 48、预热 `prewarmAudioPlayerCount` 为 12；满容量时按播放顺序链表回收最早的声音。空间音效的滚降模式与距离由 `sfxRolloffMode`、`sfxMinDistance`、`sfxMaxDistance` 配置，`AudioPlayer` 创建音源时读取；常驻场景取 `Linear`、3 米与 60 米。背景音乐使用管理器上的独立循环音源。

`FeedbackEventSO` 是跨模块的音效请求入口，`AudioRequest` 携带音效类型和可选世界坐标。`AudioPlayerManager` 统一订阅并负责本地播放；联网时再将请求交给本地玩家的 `NetworkAudioPlayer`，由其通过 Command 和排除拥有者的 ClientRpc 转发给其他观察者。省略坐标的请求在所有客户端都按 2D 音效播放。

`Assets/Core/SO/Events/FeedbackEvent.asset` 和 `DestructionEvent.asset` 分别传递音效请求与命中通知。油桶命中由 `BarrelFlight` 和 `DestructionSync` 分别在投掷端和观察端发布。`AudioTriggerManager` 订阅命中通知并按攻击类型映射音效：普通攻击的破坏请求 `AudioType.RockBroken`，油桶爆炸请求 `AudioType.BarrelExplosion`，位置都取自命中包的世界命中点。`InventoryManager` 在实际拾取到物品后按掉落物位置请求 `AudioType.PickUp`。命中音效与拾取音效都只在本机播放，不进入网络音频转发。链路见 `../Multiplayer/Sync_Protocol.md` 的「音频事件」与「破坏事件」章节。

`AudioItem` 为每个片段保存局部音量 `volume`，实际音量等于该值乘以管理器总音量；背景音乐的实际音量等于 `bgmVolume` 乘以当前片段的局部音量，播放中修改总音量或配置表都会在 `Update` 里同步到音源。

岩石碎裂音效为 `Assets/Materials/SFX/岩石碎裂.wav`，单声道 PCM，按 `AudioType.RockBroken` 登记在 `AudioConfigSO`。素材选用 OpenGameArt 上 rubberduck 的 [75 CC0 breaking / falling / hit sfx](https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx)，许可为 CC0 1.0。

音效素材由 `Tools/AudioTools/normalize_sfx.py` 统一规范化后写回 `Assets/Materials/SFX/`；背景音乐位于 `Assets/Materials/SFX/BGM/`，`MonkeysSpinningMonkeys.ogg` 为 Kevin MacLeod 的 CC BY 4.0 曲目，来源、转码与响度处理见同目录 `BGM_CREDITS.md`。

`Assets/Tests/Editor/AudioPlayerTests.cs` 覆盖世界原点、带位移与旋转的管理器下的世界坐标、不同位置间复用、3D 切回 2D、重复停止、播放结束回收、顺序选取与真实配置的跑步片段循环。`AudioEventRoutingTests` 覆盖命中与拾取音效的本地播放及攻击类型映射，`CharacterAudioEmitterTests` 覆盖音效组件接线与起跳边沿判定。

## Addressables

- 配置目录为 `Assets/Plugins/AddressableAssetsData/`。
- 插件通过 GUID 链路解析配置：`ProjectSettings/EditorBuildSettings.asset` 记录 `DefaultObject.asset`，后者记录 `AddressableAssetSettings.asset`。
- 分组为内建的 `Built In Data` 和默认组 `Scenes`。
- 激活的构建脚本为 `BuildScriptPackedMode`。`Local.BuildPath` 与 `Local.LoadPath` 引用 `Addressables.BuildPath` 和 `Addressables.RuntimePath`，构建产物位于 `Library/com.unity.addressables/`。
- 内容状态文件位于 `Assets/Plugins/AddressableAssetsData/Windows/addressables_content_state.bin`，路径由 `GetContentStateBuildPath()` 按配置目录与平台子目录求值。
- 移动配置目录时，先让资源库完成该目录变更，再重新加载脚本域，然后核对 `ConfigFolder` 指向新目录。`AddressableAssetSettings` 的 `AssetPath` 与 `ConfigFolder` 在设置对象首次访问时求值，并在该脚本域内保持不变；在资源库完成目录变更前求值会得到变更前的位置，构建、Analyze 与内容更新随后按该位置创建目录。

## Lua 开发环境

`Assets/Plugins/XLua/Src/` 保存官方运行库与编辑器代码生成器，`Assets/Plugins/XLua/Editor/XLuaUnityDefaultConfig.cs` 提供 Unity 类型过滤配置。`Assets/Plugins/XLua/Resources/xlua/` 保存官方辅助模块。来源、目录职责与脚本加载入口见 `Assets/Plugins/XLua/README.md`，许可见同目录 `LICENSE.TXT`。

`Assets/Plugins/x86_64/xlua.dll` 供 Windows x64 编辑器与 Player 加载，平台范围由相邻 `.meta` 配置。`XLua/Generate Code` 将互调代码输出到 `Assets/Plugins/XLua/Gen/`，运行库与生成代码同属 `Assembly-CSharp`。

`My_3DProject/Lua/验证 xLua 环境` 菜单由 `Assets/Plugins/XLua/Editor/ProjectXLuaDependencyCheck.cs` 提供，检查原生库加载、Lua 运算、Lua 调用 C#、Unity API 访问和自定义模块加载。该入口也支持 Unity `-executeMethod ProjectXLuaDependencyCheck.Run`。

Rider 的 Lua 编辑支持由 EmmyLua2 提供，并依赖 LSP4IJ。本机 Rider 2026.2 配置目录安装 EmmyLua2 `0.24.0.115-IDEA262` 与 LSP4IJ `0.21.0`。Lua 执行由 Unity 内的 xLua 提供，断点调试通过业务 Lua 启动入口连接插件调试器。

## Player Settings 与输入

- `ProjectSettings/ProjectSettings.asset` 的 `activeInputHandler` 为 `1`，只启用 `Input System Package (New)`。旧 `UnityEngine.Input` API 在运行时不可用。
- 输入资产是 `Assets/Core/Input/PlayerControls.inputactions`，其导入器设置 `generateWrapperCode` 生成包装类 `Assets/Core/Input/PlayerControls.cs`，JSON 内嵌在代码里，不需要 Inspector 引用。
- `ProjectSettings/InputManager.asset` 保留旧轴定义，项目脚本不读取。
- `PersistentScene` 的 `EventSystem` 使用 `InputSystemUIInputModule`，动作资产为包的 `DefaultInputActions`，`CursorLockBehavior` 为默认的 `OutsideScreen`。
- `Assets/Plugins/Mirror/` 中有若干脚本使用旧 `Input` API，这些类型不在 `Assets/Core` 的场景、Prefab 或脚本引用内，也不在构建场景内。

## NetworkManager 对象

`PersistentScene` 中的 `NetworkManager` 常驻对象承载 `Mirror.NetworkManager`、`Mirror.NetworkManagerHUD`、`kcp2k.KcpTransport` 与 `AutoStartClient`，是传输参数、连接地址、玩家 Prefab、出生点模式和自动连接的配置入口。参数值见 `Mirror_KCP_Config.md`。

## NetworkPlayer Prefab

路径：`Assets/Core/Prefabs/System/NetworkPlayer.prefab`

根节点共 8 个组件，顺序如下：

1. `Transform`
2. `Mirror.NetworkIdentity`
3. `Mirror.NetworkTransformReliable`
4. `CharacterController`
5. `PlayerCharacterController`
6. `CharacterIdSync`
7. `CharacterMotionSync`
8. `PlayerSpawnPointReceiver`

`NetworkTransformReliable` 使用 `ClientToServer`，同步位置和旋转，启用变化检测、旋转压缩和插值。根节点承担网络身份、网络同步与碰撞，`PlayerCharacterController` 持有移动参数；根节点下嵌套 `NetworkGamePlayModule.prefab` 实例，其中的 `NetworkAudioPlayer` 和 `DestructionSync` 分别转发音效请求和破坏请求，并在远端破坏结算后发布表现通知，`EnemyFootTracker` 与箭头子对象 `EnemyFootArrow` 也随该模块挂载；`Attack` 所在的 `LocalGamePlayModule.prefab` 由组装链路只为本地拥有者装配。

## 角色表现资源

`NetworkCharacterManager.characters` 按角色编号保存完整角色 Prefab，每个角色只维护一份：

| 角色编号 | 完整角色 Prefab |
|---|---|
| `0` | `Assets/Core/Prefabs/Characters/娜娜莉（华丽飞踢）.prefab` |
| `1` | `Assets/Core/Prefabs/Characters/娜娜莉（学园之星）.prefab` |

完整角色 Prefab 同时包含模型、Animator、相机、`AudioListener`、`ThirdPersonCamera`、`PlayerCharacterController`、`CharacterController`、骨骼跟随和 DynamicBone 配置。单机直接使用完整 Prefab；联机实例化后由 `NetworkCharacterManager` 根据身份启停子组件。这样身份差异属于运行时状态，不再通过复制 Prefab 表达。

两份角色 Prefab 都是 `Assets/Core/Prefabs/Characters/CharacterRig.prefab` 的 Prefab Variant。`CharacterRig` 保存两份角色共用的 `CharacterController`、`CharacterVisual`、`PlayerCharacterController`、`PlayerSpawnPointReceiver`，以及 `Main Camera` 与 `LocalGamePlayModule` 两个嵌套 Prefab 实例；角色 Prefab 只保存模型层级、根节点 `Animator` 和模型相关覆盖。相机、控制器与出生点接收逻辑只在 `CharacterRig` 维护一份。

默认编号取客户端本机的 `NetworkCharacterManager.defaultCharacterId`，由本地玩家启动时上报，服务器进程内的该字段是兜底编号。

模型由 `NetworkCharacterManager` 挂在 `NetworkPlayer` 下，子模型的 `PlayerCharacterController` 与 `CharacterController` 停用，根节点承担网络 Transform、运动和碰撞。重绑直接绑定视觉 Prefab 已配置的 Animator，保留根 `CharacterMotor` 的速度与代码状态。

### 角色动画 Controller

`Assets/Materials/Models/Resources/CharacterLocomotion.controller` 是共用逻辑资产，Animator 窗口维护 Grounded 内的 Direct 混合树、Run 与 Sprint 的方向混合树，以及 Grounded 与 Jump 之间的转换。参数、过渡时长和落地过渡的中断行为见 `../Character/Character_Guide.md` 的“编辑器动画配置”。两份完整角色 Prefab 的根 Animator 使用 Normal 更新模式，在 Update 阶段采样动画参数，与运动写入的接地信号同帧。

| 角色 | Animator Controller 引用 |
|---|---|
| 华丽飞踢 | `Assets/Core/Animations/Characters/娜娜莉（华丽飞踢）.overrideController` |
| 学园之星 | `Assets/Core/Animations/Characters/娜娜莉（学园之星）.overrideController` |

两份 `AnimatorOverrideController` 共用逻辑资产，各覆盖待机、跳跃和两组十方向移动，共 22 个有效片段槽位。角色片段通过覆盖资产 Inspector 配置，每个完整角色 Prefab 的 Animator 引用对应覆盖资产。角色 Prefab 的 Root Motion 均关闭，模型目录只保存 FBX、Avatar、材质和贴图等导入资源。

`CharacterAnimator` 使用 Animator 已绑定的 Controller 执行初始化、参数写入与落地首帧处理。模型重绑与销毁保持共用覆盖资产引用有效，各 Animator 的参数独立。

### 华丽飞踢模型与 Avatar 导入

模型配置文件为 `Assets/Materials/Models/Character/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`，角色视觉源和各用途 Variant 引用同一模型 Avatar。

该文件的 Avatar 固化原 `humanDescription`，脸部控制根 `mouth` 不映射为 `Jaw`。导入类型为 Humanoid，人形映射保留，`autoGenerateAvatarMappingIfUnspecified` 关闭，导入后 Avatar 有效、为 Humanoid，Jaw 映射数为零。

`mouth` 是嘴唇、嘴角和牙齿控制骨骼的父节点。映射为 Jaw 会在通用人形动画求值时引起面部蒙皮变形。重新导入或替换模型时核对显式映射、自动映射开关与两套 Prefab 的 Avatar 引用。骨骼验证方法见 `../Character/Character_Guide.md` 的“人形映射与面部骨骼”。

### 学园之星裙摆 Prefab 配置

`Assets/Core/Prefabs/Characters/娜娜莉（学园之星）.prefab` 保存裙摆 DynamicBone 与碰撞器配置，模拟起点取裙骨链下段，每条裙链引用骨盆与两侧大腿的碰撞器。

裙腰不产生模拟偏转，大幅抬腿存在局部穿模，骨端胶囊测试不覆盖整片裙面。

## Inspector 配置提示

常驻 `NetworkManager` 对象上的 `AutoStartClient` 字段显示中文 Tooltip，说明自动连接的运行环境、地址配置入口和重试间隔。连接地址统一填写在 Mirror `NetworkManager` 的 `Network Address`，使用 IP 或主机名。自动连接和 HUD 连接共用 `networkAddress`，端口由同一对象上的 `KcpTransport.Port` 提供。

`PersistentScene` 中 `NetworkCharacterManager` 的 `characters` 列表与默认编号显示中文 Tooltip。列表下标从 `0` 开始，每个位置配置一份完整角色 Prefab；单机、联机本地和远程身份共用该位置的 Prefab。

`standalonePlayer` 引用常驻场景内的单机角色实例，通过该引用直接启停单机角色。单机相机、控制器和监听器的引用当前均绑定该角色内的 `Main Camera`。新加入的单机角色与相机需要手动配置引用。

`Attack` 和 `ThirdPersonCamera` 保留各自的序列化引用与配置，组件自行持有输入读取器与本实例的运行状态。`Attack` 通过 `AttackSync` 判定网络身份并提交攻击请求，`ThirdPersonCamera` 通过轨道状态、光标控制与障碍避让对象更新镜头；本地攻击检测配置统一位于 `VoxelPlatformDestruction`。

`VoxelPlatformManager` 的运行期调优字段按源对象刷新、碎块与分块资源池分组；`VoxelPlatformDestruction` 的字段按本地攻击检测分组，带中文 Tooltip 与最小值限制。配置不写入烘焙数据，调整后不需要重烤平台；碎块层名允许工程里没有对应层，此时碎块保持原有层。

## 验证覆盖

`Core.EditorTests` 覆盖单机角色引用绑定、表现模式切换、两份完整角色 Prefab、出生点高度、两份角色动画覆盖资产的完整性和 `characters` 列表绑定。`Core.Networking.PlayModeTests` 覆盖共享角色 Prefab 在单机、联机本地和远程身份下的组件启停、模型延迟挂载后的 Controller 绑定与初始化。场景与 Prefab 的序列化引用均可解析。构建输出根目录为 `D:/Unity/Releases/3D_MultiplayerGame/`，客户端与专用服务器分别输出到 `Client/` 与 `Server/`。

