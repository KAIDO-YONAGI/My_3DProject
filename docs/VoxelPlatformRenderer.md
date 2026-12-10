# 体素平台：实现、数据组织与性能

体素平台用方块记录保存布局与状态，用分块网格承担视觉和碰撞，破坏时按需生成碎块。编辑器烘焙负责生成初始几何，运行时负责查询、状态修改和局部重建。

## 1. 系统结构与职责

### 1.1 平台的两种表示

| 表示 | 组成 | 使用方式 |
|---|---|---|
| 独立方块 | Cube 容器、完整块 `Intact`、预切碎块 `Fragments` 及各自组件 | 直接编辑对象，由方块自身处理渲染、碰撞与交互 |
| 烘焙平台 | 方块记录、分块合并表面、分块碰撞和碎块 Prefab 引用 | 编辑源布局后烘焙，运行时通过平台接口修改状态 |

`_Authoring.prefab` 保存完整编辑源，配对运行 Prefab 保存烘焙结果；场景平台也可以直接保存自己的烘焙结果。六层平台各自持有数据，第一层 `CenterDisk` 通过 `VoxelPlatformBakeExclusion` 保留独立方块，合并区域覆盖其外围。

```text
平台根：VoxelPlatformRenderer
├─ CombinedSurface       按分块、材质组织的合并表面
├─ CombinedCollision     按分块组织的 MeshCollider
├─ CenterDisk            第一层的独立方块区
└─ FragmentsRuntime      按需创建，承载运行时碎块实例
```

依据：[场景区域划分](../Y_MultipleAgentWorkflow/Scene/Scene_Guide.md#minecraftclassicplatform)、[编辑源与运行资源](../Y_MultipleAgentWorkflow/Project/Project_Guide.md#圆形平台资源)、[平台组件](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs#L13)。

### 1.2 数据由谁持有

| 持有者 | 职责与数据范围 |
|---|---|
| `VoxelPlatformRenderer` | 保存烘焙记录与生成节点引用，承接 Unity 生命周期和单块状态接口 |
| `VoxelPlatformRuntime` | 每个平台独立持有的普通 C# 对象，组合方块表、查询索引、构建器、源同步与碎块池 |
| `VoxelPlatformResources` | 持有平台根与视觉、碰撞、碎块节点，按需创建节点并释放运行生成物 |
| `VoxelPlatformRegister` | 玩法场景中的平台引用与稳定 ID 数组，场景加载时发布注册事件 |
| `VoxelPlatformDestruction` | 常驻破坏入口，持有平台注册表、攻击配置及区域查询缓冲 |
| `VoxelPlatformManager` | 常驻运行参数，提供刷新间隔、碎块层与池容量设置 |

常驻组件位于 `PersistentScene/Managers`。注册表使用 `List<RegisteredPlatform>` 保存平台、ID 和所属 Scene，ID 查找与注册检查遍历该列表，场景卸载按 Scene.handle 移除记录；方块明细留在所属平台。

依据：[Runtime 组合](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L35)、[资源管理](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformResources.cs)、[平台注册](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRegister.cs#L19)、[注册表维护](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs#L87)。

## 2. 从实现到指标的推导

这一节逐项说明优化改了什么、改变了哪个中间量、中间量怎样换算到指标。每项给出当前代码位置，并用引入该改动的提交说明改动前的形态。实测数值来自六平台无破坏场景的两组采样：同视角 Game View Statistics 截图，以及两次各 300 帧的 Profiler 标记统计。原始数据与完整结果见[性能对比](performance/VoxelPlatformBakingBenchmark.md)。

涉及的提交是：`45211f8` 引入分块可见面渲染的运行时版本；`d652ad8` 把合并移到编辑器烘焙并剥离源层级；`bf26a3f` 把命中反查限定到分块；`a9af5b0` 把碎块改为纯碎片模板并加实例池。查看某个提交的具体改动，用 `git show <提交> -- <文件路径>`。

### 2.1 逐块对象改成分块按材质合并

平台现在的视觉来自分块合并表面。`VoxelPlatformMeshBuilder.RebuildChunk` 遍历一个分块的活动方块，按 `Material` 分组，把同材质方块的可见面变体与矩阵装进 `CombineInstance`（`VoxelPlatformMeshBuilder.cs:102-119`），再对每组调用一次 `mesh.CombineMeshes`（`:125-139`），生成一个网格、一个表面对象和一个 `MeshRenderer`（`:141-174`）。

改动前，同一件事发生在运行时。`45211f8` 的版本在 Play 时扫描全部子 `MeshFilter`，逐块建立运行记录，把源渲染器关掉，再在运行时合并：

```csharp
foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
{
    ...
    renderer.forceRenderingOff = true;
    ...
}
foreach (Vector3Int chunk in chunks.Keys) RebuildChunk(chunk);
```

`d652ad8` 删掉这段采集与合并，`OnEnable` 改为加载烘焙结果：

```csharp
private void OnEnable()
{
    if (HasBakedSurface) UseBakedSurface();
}
```

现在的加载路径是 `VoxelPlatformRuntime.UseBakedSurface`（`VoxelPlatformRuntime.cs:50-60`）：把方块记录转成运行记录、重建占据索引与查询索引，再登记烘焙表面。它不再遍历源对象，也不再生成初始几何。

中间量是渲染对象的数量。改动前，`Platform_Circle_R25` 的 Prefab 里有 1,976 个 Cube 的嵌套实例，每个实例带一个 `MeshFilter` 和一个 `MeshRenderer`，文件 132,502 行；改动后同一个平台是 164 个表面对象、44 个碰撞体、0 个嵌套实例，文件 112,079 行。六个平台合计从 11,776 个方块对象变成 984 个表面对象、264 个碰撞体。

观测到的 Batches 是 5,511 降到 989。换算过程如下：未烘焙时绘制单位是方块，5,511 次除以 11,776 个方块得到可见率约 46.8%，其余方块被视锥剔除；烘焙后绘制单位是表面，984 个表面几乎全部进入视野，实测 989 次，多出的 5 次来自场景其他对象。批次数从“可见方块数”变成“可见表面数”，与方块总数解耦。Shadow casters 从 2,886 降到 547 是同一件事在投影对象上的表现：投影单位也从每块一个变成每表面一个。

### 2.2 六邻域剔面

`VoxelPlatformGeometry.VisibleMask`（`VoxelPlatformGeometry.cs:85-101`）用占据索引查六个方向的邻居，把朝向空位的面记进六位掩码；`GetVariant`（`:103-135`）按三角形法线把面归到六个方向，丢掉掩码为 0 的面，只保留索引；`RebuildChunk` 对掩码为 0 的方块直接跳过（`VoxelPlatformMeshBuilder.cs:106-108`）。

改动前，每个方块绘制完整立方体。源 Cube 网格是 24 个顶点、36 个索引，12 个三角形。

中间量是平台自身的三角形数。按当前烘焙数据逐块计算掩码，11,776 个方块合计 49,584 个三角形；如果每块都绘制完整立方体，是 141,312 个，剔面后减少 64.9%。掩码实际只有 9 种，其中只有上下两面可见的掩码覆盖 92.9% 的方块，每块 4 个三角形。

观测到的 Tris 是 296.9k 降到 271.8k，减少 8.5%。平台部分的换算：未烘焙时可见的 5,511 个方块按每块 12 个三角形算约 66,132 个，烘焙后是 49,584 个，差 16,548 个；实测总量减少 25,100 个，剩余约 8,550 个来自场景其他对象与两次采样的差异。总降幅小于平台自身降幅，因为平台只占场景绘制三角形的一部分。

这组推导把“剔掉 64.9% 的方块三角形”和“总量只降 8.5%”对上了：后者是场景口径，前者是平台口径，两者不能直接比较。

### 2.3 分块碰撞

`VoxelPlatformCollisionBuilder.RebuildChunk`（`VoxelPlatformCollisionBuilder.cs:78-131`）把分块内活动方块的完整网格合并，`convex = false`（`:123`），每个非空分块生成一个 `MeshCollider`（`:120-130`）。视觉网格经过剔面，碰撞网格使用完整方块，两者分开生成。

改动前，每个 Cube 对象带自己的 `BoxCollider`，一块一个。

中间量是碰撞体数量。圆形平台从每块一个的 1,976 个降到 44 个，六个平台从 11,776 个降到 264 个。碰撞三角形的总量不变，因为合并的是完整方块网格。

观测到的物理单次平均耗时：`Physics.Simulate` 从 0.1290 降到 0.1137 ms，减少 11.8%；粗筛 `broadPhase` 从 0.0180 降到 0.0091 ms，减少 49.1%；窄相 `rigidBodyNarrowPhase` 从 0.00225 升到 0.00235 ms，增加 4.3%。

推导：粗筛按碰撞体的包围盒对做，数量降到分块数量级后，粗筛的单次成本接近减半。窄相处理实际三角形，碰撞网格保留完整方块，三角形总量没有减少，合并后的单个网格更大，单次耗时反而略升。整体 11.8% 的下降是这两部分的加权结果。这组数据同时说明碰撞体数量减少不等于碰撞三角形减少。

### 2.4 编辑器预计算与源层级剥离

`VoxelPlatformBaking.Bake`（`Baking/Editor/VoxelPlatformBaking.cs:20`）在编辑器里完成采集、剔面与合并，把网格写成子资产，并调用 `VoxelPlatformRenderer.CaptureResourceRoots`（`:89`）回写组件节点引用；`VoxelPlatformRendererBaker.BakeAndStripSourceHierarchy`（`Baking/Editor/VoxelPlatformRendererBaker.cs:103`）保存后调用 `StripSourceHierarchy`（`:166`），用 `DestroyImmediate` 删掉参与合并的 Cube 容器（`:201`、`:207`）。

中间量有两项。第一项是场景对象数：`Platform_Circle_R25` 的 Prefab 从 1,976 个嵌套 Cube 实例、132,502 行，变成 164 个表面对象、44 个碰撞体、112,079 行；六个平台加载时不再创建 11,776 个 Cube 及其碎块层级。第二项是剔除与调度的输入规模：渲染对象从 11,776 个降到 984 个。

观测到的标记耗时：`CullScriptable` 平均从 0.449 降到 0.188 ms，减少 58.1%；`SceneCulling` 从 0.175 降到 0.068 ms，减少 61.1%；`RenderLoop.ScheduleDraw` 从 1.897 降到 0.431 ms，减少 77.3%；`PlayerLoop` 从 5.077 降到 2.984 ms，减少 41.2%。

推导：剔除和调度的成本随渲染对象数增长，对象数降到原来的 8.4%，这几个标记的降幅在 58% 到 77% 之间，方向和量级一致。每项还包含其他因素，`PlayerLoop` 的 41.2% 是整体观测值，性能文档没有把各项贡献拆开。

### 2.5 破坏帧的更新范围

`VoxelPlatformChunkUpdates.Mark`（`VoxelPlatformMeshBuilder.cs:339-349`）把方块自身所在分块和已占据邻居所在分块加入 `HashSet`，`Flush`（`:352-355`）对去重后的分块各重建一次。

命中反查来自 `bf26a3f`。改动前，一次命中要遍历整个平台的方块表；改动后先由 Collider 定位分块，再只遍历该分块的候选。提交新增了两个入口：

```csharp
internal bool TryGetChunk(Collider collider, out Vector3Int chunk) { ... }
internal bool TryGetBlocksForCollision(Collider collider, out List<VoxelPlatformBlock> blocks) { ... }
```

第二个入口在后续重构里改成了运行时的两段调用，当前实现是 `VoxelPlatformRuntime.TryGetBlockPosition`（`VoxelPlatformRuntime.cs:111-119`）：`Collisions.TryGetChunk` 取得分块，`blocks.TryGetChunkBlocks` 取得该分块的列表，后续只在这个列表里比较包围盒。`TryGetChunk` 现在是 `VoxelPlatformCollisionBuilder.cs:36-41`，`colliderChunks` 字典按 Collider 直接查分块（`:21`、`:129`）。

中间量是候选数量与重建范围。命中候选从整个平台的 1,976 个方块降到单个分块的方块，单层布局下 8 格分块最多 64 块。一次破坏重建的分块数量从最多 7 个（自身加六向邻居）降到最多 5 个（平面布局没有上下邻居）。

观测：破坏行为不在本次采样范围里，测试不涉及破坏，所以这里只有数量上限的推导，没有实测降幅。

### 2.6 碎块实例池

`a9af5b0` 把破坏时的实例化换成按来源 Prefab 取池实例。改动前：

```csharp
GameObject instance = UnityEngine.Object.Instantiate(block.FragmentPrefab);
```

改动后：

```csharp
GameObject instance = Take(fragment.FragmentPrefab);
```

当前实现是 `VoxelPlatformFragments.Spawn`（`VoxelPlatformFragments.cs:40-77`）取实例、摆位、绑定回收；`Take`（`:128-143`）在池空时才 `Instantiate`，`Return`（`:146-158`）把实例停用入池，池上限读取 `FragmentPoolCapacity`（`VoxelPlatformManager.cs:18`，默认 16）。

中间量是实例化次数与实例上的渲染对象。每个碎块实例来自 `Fragments.prefab`，含 16 个带 `MeshRenderer` 与 `MeshCollider` 的切片。一次破坏 N 块，首次需要 N 次实例化，之后同材质的破坏从池里取。

观测：破坏路径没有实测数据。`PlayerLoop` 的 GC 总分配减少 28.3% 同时包含网络与日志路径，不能单独归因到碎块池。

### 2.7 变体缓存与构建缓冲

`VoxelPlatformGeometry.GetVariant`（`VoxelPlatformGeometry.cs:103-135`）以源 Mesh 和掩码为键缓存派生网格，六面全可见时直接返回源 Mesh（`:106`）；`VoxelPlatformCombineBuffer` 按数组长度分桶复用 `CombineInstance[]`（`VoxelPlatformCombineBuffer.cs`）。

中间量是变体生成次数。六个平台各有 1 个源网格、9 种掩码，也就是每个平台至多生成 9 个变体，与方块的 1,976 块数量无关。没有缓存时，每次分块重建都要为块内每个方块重新做一遍网格复制与三角形过滤。

观测：变体生成的独立计时没查到。性能文档把变体缓存列为“本次没有量化收益”的机制，只记录它能复用相同结果。

### 2.8 源对象轮询

`VoxelPlatformRuntime.RefreshChangedBlocks`（`VoxelPlatformRuntime.cs:180-186`）在有源对象时按间隔检查启停与变换，无源平台直接返回。

中间量是无源烘焙平台的逐块检查次数：0 次。观测：`VoxelPlatformRenderer.LateUpdate` 的标记中位数两侧都是 0.0015 ms，没有可量化下降。

### 2.9 分块尺度的取舍

分块大小同时影响三件事：合并后的对象数量、剔除粒度、单次重建规模。分块越小，剔除越细，但表面对象与碰撞体数量越多；分块越大，合并越彻底，单次重建要遍历的方块越多。当前取值是 8 格，圆形平台覆盖范围对应 44 个非空分块，六个平台 264 个，表面对象 984 个。这组数字全部由分块尺度决定，调整它等于同时改变 2.1 和 2.3 的中间量。

视觉剔面只作用于轴对齐的单位方块，其他几何保留完整表面；变体保留源顶点属性，只替换索引。同材质组读取该材质的渲染配置，同一材质的阴影、层和探针等配置只有一份。缓存和对象池保留资源，收益同时伴随内存占用；运行时重建仍执行网格合并与碰撞网格更新，首次创建、容量增长及表面记录列表仍产生分配。

## 3. 数据组织与读写流程

### 3.1 源布局与持久化结果

| 数据 | 源布局中的形式 | 烘焙结果的存储位置与形式 |
|---|---|---|
| 方块布局和初始状态 | Cube 层级中的 Transform、对象启停与组件设置 | 平台组件的 `bakedBlocks`，类型为 `List<VoxelPlatformBakedBlock>`，保存位置键、分块键、遮挡资格、初始启停与几何 |
| 网格、材质和碎块来源 | MeshFilter、MeshRenderer 与 Cube Prefab 引用 | 方块记录保存 Mesh、Material 与放置矩阵；`bakedFragments` 按方块位置保存碎块 Prefab 与碎块矩阵；`bakedRenderSettings` 按材质保存渲染配置，资源内容共享 |
| 合并视觉与碰撞 | 从各块完整几何采集 | 组件的 `bakedChunks` 保存分块位置、材质表面列表与碰撞记录，引用生成对象及 Mesh |
| 生成网格资产 | 烘焙时计算 | 作为子资产保存在 `Assets/Materials/MinecraftClassic/Generated/`；生成对象位于平台的视觉、碰撞节点下 |

`bakedBlocks`、`bakedChunks`、`bakedFragments` 与 `bakedRenderSettings` 随运行 Prefab 或场景组件序列化。烘焙方块记录舍弃源对象引用，保留源 Mesh 供局部重建；碎块来源与渲染配置分开保存，同一材质只存一份配置。

每块有两份矩阵：`Matrix` 存在方块记录里，将 Intact 网格局部空间变换到平台局部空间；`FragmentMatrix` 存在碎块来源记录里，将 Cube 容器变换到平台局部空间，供碎块摆位。位置键取变换后的网格包围盒中心，包含高度。键计算先按 `PositionPrecision` 量化局部中心，再按 `ChunkSize` 向下取整得到分块键；参数取值见源码。

依据：[序列化字段](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs#L16)、[方块与烘焙记录](../Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformData.cs#L78-L126)、[采集与落格](../Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs#L49)、[键计算](../Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformGeometry.cs#L26)、[网格保存](../Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs#L108)。

### 3.2 加载后的运行记录与索引

`UseBakedSurface` 先清理运行状态，再把每条烘焙记录转换为新的 `VoxelPlatformBlock` 类对象，登记按材质与按位置的附属表，最后接入现成表面与碰撞。修改 `Active` 只作用于当前运行状态，烘焙记录提供重新加载时的初始值。源布局预览使用相同的运行记录，源组件引用登记在方块表的源引用表里，烘焙加载时不登记。

| 结构 | 保存的数据 | 读取与更新 |
|---|---|---|
| `chunks` | `Dictionary<Vector3Int, List<VoxelPlatformBlock>>`，运行方块的主集合，只含落格、启停与几何 | 按分块取局部列表；破坏后保留原记录，用 `Active` 过滤，恢复时复用 |
| `occupied` | 位置键 → `VoxelPlatformBlockOccupancy`，保存所属分块与启停 | 剔面与分块刷新直接查表；按位置查找方块时先取分块，再回到分块列表取记录 |
| `renderSettings` | 材质 → `VoxelPlatformRenderSettings` | 合并表面与碰撞体按材质取同一份配置 |
| `fragments` | 位置键 → `VoxelPlatformFragmentSpec` | 破坏时按方块位置取碎块来源与装配矩阵 |
| `sources` | 位置键 → `VoxelPlatformSourceBinding`，只在编辑布局登记 | 源布局轮询、恢复与烘焙剥离读取 |
| `horizontalColumns` | 世界 XZ 分块列 → 方块引用列表 | 圆形攻击读取相交列；平台世界矩阵变化时在查询前重建 |
| 表面、碰撞映射 | 分块键 → 表面列表或碰撞记录 | 重建时替换相应分块的生成结果；加载表面时复制列表容器，沿用对象及 Mesh 引用 |
| `colliderChunks` | Collider → 分块键 | 命中先定位分块，再检查该分块活动方块的局部包围盒 |

附属表与主集合按位置或材质关联，状态变化直接可见。字典提供按键访问，列表组织局部候选；方块记录本身仍是分散的托管对象。查询读取这些内存结构，加载时的记录转换与索引建立也有 CPU 和内存成本。

依据：[加载与转换](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L52)、[分块表与附属表](../Assets/Core/Scripts/VoxelPlatform/Data/VoxelPlatformBlockTable.cs#L9)、[世界列索引](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTargeting.cs#L19)、[表面登记](../Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs#L62)、[碰撞反向映射](../Assets/Core/Scripts/VoxelPlatform/Collision/VoxelPlatformCollisionBuilder.cs#L21)、[命中解析](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L111)。

### 3.3 缓存、缓冲与对象池

| 数据类别 | 组织形式与读取 | 归还或失效规则 |
|---|---|---|
| 可见面变体 | 每个平台的 `meshVariants` 按源 Mesh → 掩码 → Mesh 缓存，六面全可见直接使用源 Mesh | 重建时按需生成；烘焙成品加载时直接使用，首次破坏仍可能生成变体；平台清理释放派生 Mesh |
| 合并工作数据 | 构建器保留材质分组字典、分组列表与实例列表；`CombineInstance[]` 按精确长度分桶 | 容器清空后复用；数组归还前清除资源引用，缓存上限按数组个数计算 |
| 查询与结算工作数据 | 常驻服务复用区域体积列表，各平台复用目标列表、去重集合与待重建分块集合 | 每次请求填充工作容器；射线查询由一次 `Physics.RaycastAll` 取得全部命中 |
| 分块对象与 Mesh | 视觉、碰撞构建器分别维护对象栈与 Mesh 栈 | 运行生成物替换时归还，超出容量时释放；烘焙生成物只停用，保留初始资源供重载 |
| 碎块实例 | Prefab → 闲置实例栈，位置 → 活动实例，实例 → 来源与位置 | 寿命结束或方块恢复时停用归还，闲置上限按 Prefab 计算，超额销毁 |
| 碎块运动状态 | 每个 `FragmentBurst` 保存切片 Transform、初始局部姿态与 Rigidbody 引用 | 复用时恢复初始姿态、清零速度并重设计时；切片 Collider 列表每次启用重新收集 |

上述几何缓存、构建缓冲和实例池均由各平台独立持有；区域体积列表由常驻破坏服务持有。池与合并数组缓存的容量限制保留数量，实际内存还取决于网格、数组长度和 Prefab 复杂度。

依据：[变体缓存](../Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformGeometry.cs#L103)、[构建器工作数据](../Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs#L25)、[数组缓存](../Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformCombineBuffer.cs#L13)、[碎块映射与池](../Assets/Core/Scripts/VoxelPlatform/Fragments/VoxelPlatformFragments.cs#L16)、[姿态与刚体状态](../Assets/Core/Scripts/VoxelPlatform/Fragments/FragmentBurst.cs#L101)。

### 3.4 状态修改、重建与释放

```text
破坏请求
  → 索引筛选目标，精确检查候选
  → 将活动方块设为 Active=false，取得并启用碎块
  → 使用旧占据索引收集自身和六向邻块所在分块
  → 更新变化位置的占据项
  → 对去重后的分块同步重建视觉与碰撞
```

重建遍历整个受影响分块的记录，跳过不活动项，再生成该分块的完整结果。邻块接触面随破坏暴露，因此跨分块邻居也参与重建。一次批量调用中，目标在收集阶段按活动状态过滤且不重复，分块通过集合去重；连续调用多个单块接口仍分别重建。

恢复通过 `SetBlockActive(localPosition, true)` 修改原记录，归还对应碎块，并更新占据项与受影响分块。碎块寿命结束只回收表现实例，方块状态由恢复接口控制。

| 生命周期或变化 | 数据处理 |
|---|---|
| 有源对象的启停变化 | 按刷新间隔读取，局部更新运行记录与分块 |
| 有源对象相对平台的变换变化 | 重新采集完整源布局并建立索引与几何 |
| 平台根变换变化 | 方块继续使用平台局部数据，生成子对象随根节点变换；世界列索引在圆形查询前校验并更新 |
| 平台禁用或重载 | 恢复源渲染设置，清空运行记录与索引，释放派生网格、运行生成物和整套碎块池，停用烘焙生成物 |
| 平台重新启用 | 有完整烘焙数据时，从初始记录建立运行状态并启用保存的表面与碰撞 |
| 玩法场景卸载 | 常驻服务移除该场景的平台登记，平台按自身生命周期清理资源 |

组件中的烘焙记录与资源引用保留，部分托管容器清空后仍保留容量。批量结算和分块重建在本次调用内同步完成，破坏帧承担查询、碎块装配、几何生成与碰撞更新成本。

依据：[批量结算](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L199)、[单块恢复](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L84)、[邻块收集与重建](../Assets/Core/Scripts/VoxelPlatform/Rendering/VoxelPlatformMeshBuilder.cs#L339)、[源状态同步](../Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs#L139)、[运行清理](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L185)、[场景注销](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs#L132)。

### 3.5 配置读取时点

`VoxelPlatformManager` 初始化时将序列化参数汇总为 `Settings` 值类型快照。构建器、缓冲和池创建时读取容量，源对象轮询读取刷新间隔；未加载管理器的编辑器与单场景路径使用默认设置。管理器按需解析碎块层并缓存有效索引，层不存在时碎块沿用原有层。

`VoxelPlatformDestruction` 的 `DestroyFromAim` 每次读取本地攻击参数，显式接口使用请求参数。这些参数独立于烘焙数据，调整不需要重新烘焙。

依据：[设置快照与默认值](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformManager.cs#L40)、[轮询读取](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs#L59)、[破坏服务配置](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs#L56)。

## 4. 性能指标与实测范围

### 4.1 每帧渲染计数

Game View 的 Statistics 面板与 Profiler 的 Rendering 模块读同一组引擎计数器。计数器由引擎在提交绘制时累加、按帧归零，统计的是该帧实际提交的绘制，已经过视锥与遮挡剔除，并包含场景里的其他对象。同视角实测采用六平台截图，行为顺序是载入稳定、首层跑跳、边缘下落，过程中没有破坏，Collider 与 Rigidbody 调试绘制关闭。

Batches 是每帧处理的绘制批次总数，包含静态、动态与实例批次。一般算法是剔除后每个可见 Renderer 的每个子网格各产生一次绘制，静态、动态与实例合批把多次绘制并成一次。来源是 Statistics 的 Batches 行，对应 Profiler Rendering 模块的 `Batches Count` 计数器。项目里平台的绘制单位是材质表面，六个平台 984 个表面，实测 989 次，差 5 次是场景其他对象。实测从 5,511 降到 989，减少 82.1%，换算过程见 2.1。

Draw Calls Count 是每帧发出的绘制调用总数，包含未合批、动态合批与静态合批的调用。它只在 Profiler Rendering 模块的详情面板里，Statistics 面板没有这一行。项目没有运行时合批：动态合批在 URP 资产里关闭，静态合批没有使用，所以在本项目里它和 Batches 是同一个量，截图也不含这一项。

SetPass calls 是每帧切换着色器 Pass 的次数。算法按绘制顺序比较相邻绘制的 Pass，相同不计数，变化计一次。一个 Pass 下可以提交多个批次，所以它和批次数不是同一个量。项目的四个方块材质共用 URP Lit，关键字为空，属于同一个着色器变体；同变体材质之间在 SRP Batcher 下不产生切换，所以 984 个表面只对应几十次 SetPass，实测从 65 降到 39，减少 40.0%。这个降幅是整体渲染结果，具体来源没有单独测量。

Tris 是每帧处理的三角形数，算法是各绘制批次提交的索引数除以 3。项目的平台数据是 49,584 个三角形，与 2.2 的推导一致。截图从 296.9k 降到 271.8k，减少约 8.5%，这是场景总量，包含其他对象。

Verts 是每帧处理的顶点数，算法是各绘制批次提交的顶点数。变体保留源网格的全部 24 个顶点，只替换索引，所以剔面不改变顶点数；平台的两种表示都按每块 24 个顶点计，总量相同。截图从 293.8k 降到 279.7k，减少约 4.8%，这是场景绘制结果，成因没有分离。

Shadow casters 是每帧投射阴影的 GameObject 数。Statistics 面板按对象计数，Profiler 的 `Shadow Casters Count` 对同一个对象的每个光源各计一次。项目的表面对象继承源方块的投影设置，投影单位随合并从每块一个变成每表面一个，实测从 2,886 降到 547，减少 81.0%。

Saved by batching 是被合批合并掉的绘制调用数，算法是未合批时的调用数减去实际提交的批次数。项目两侧都是 0，因为合并由 `Mesh.CombineMeshes` 在生成阶段完成，不进入运行时的合批统计。

这组计数的降幅顺序是 Batches 82.1%、Shadow casters 81.0%、SetPass 40.0%、Tris 8.5%、Verts 4.8%。批次和投影对象的降幅接近，说明收益主要在对象与提交管理；三角形和顶点的降幅小，说明几何量不是这次改动的主要部分。这些数值来自两组截图，不是同一次采样。

### 4.2 标记耗时与聚合口径

标记由代码区间两端的打点记录。一帧内同一标记可以调用多次，帧内累计耗时是这些调用之和；Profiler 按帧保存样本，Profile Analyzer 把窗口内的样本汇总成表。平均标记耗时等于耗时总和除以出现该标记的帧数，单次平均耗时等于耗时总和除以调用总次数，两个分母不同。导出表的列名就是口径：`Total Time`、`Number of frames containing Marker`、`Count Total`、`Median Time`、`Time Lower Quartile`、`Time Upper Quartile`、`Max Time`、`GC Alloc Total (bytes)`、`GC Alloc Count`。

以导出表的两行为例：`PlayerLoop` 在烘焙后的窗口 `Total Time` 是 895.2414 ms、出现于 300 帧，相除得 `Mean Time` 2.9841 ms；`Physics.Simulate` 在未烘焙窗口 `Total Time` 是 36.5129 ms、出现于 268 帧、调用 283 次，`Mean Time` 是 0.1362 ms，单次平均是 0.1290 ms。

标记带层级深度，导出表记录 `Min Depth` 与 `Max Depth`。`PlayerLoop` 在深度 1，`Inl_UniversalRenderTotal` 与 `Physics.Simulate` 在深度 3，父子标记的耗时存在包含关系，不能相加。

本次使用的标记与实测变化：

- `PlayerLoop`：一帧主线程累计，从 5.077 降到 2.984 ms，减少 41.2%。
- `Inl_UniversalRenderTotal`：URP 渲染总标记，从 3.450 降到 1.630 ms，减少 52.8%。
- `Inl_ScriptableRenderContext.Submit`：渲染提交，从 2.366 降到 0.892 ms，减少 62.3%。
- `RenderLoop.ScheduleDraw`：绘制调度，从 1.897 降到 0.431 ms，减少 77.3%。
- `RenderLoop.DrawSRPBatcher`：SRP Batcher 普通绘制，从 0.921 降到 0.207 ms，减少 77.5%。
- `CullScriptable`：剔除，从 0.449 降到 0.188 ms，减少 58.1%。
- `SceneCulling`：场景剔除，从 0.175 降到 0.068 ms，减少 61.1%。
- `MainLightShadow`：主光阴影，从 0.716 降到 0.346 ms，减少 51.7%；中位数反而从 0.288 升到 0.362 ms，增加 25.8%。
- `SRPBatcher.Flush`：常量缓冲刷新，从 0.777 降到 0.268 ms，减少 65.6%。
- `Physics.Simulate`：物理模拟，累计从 36.513 降到 17.742 ms，调用从 283 次降到 156 次，单次从 0.1290 降到 0.1137 ms，减少 11.8%。
- `PhysX.ScScene.broadPhase`：粗筛，单次从 0.0180 降到 0.0091 ms，减少 49.1%。
- `PhysX.ScScene.rigidBodyNarrowPhase`：窄相，单次从 0.00225 升到 0.00235 ms，增加 4.3%。

这些降幅不能相加：渲染标记之间存在父子包含关系，多个标记的耗时覆盖同一段工作。均值与中位数也可能反向，主光阴影就是例子。

### 4.3 CPU、分配与内存

CPU main 是主线程一帧的处理时间，编辑器里包含编辑器工作；CPU render thread 是 Game View 渲染线程的处理时间。截图中 CPU main 从 18.5 降到 9.3 ms，CPU render thread 从 4.9 降到 3.1 ms，都是截图时刻的读数。

GPU 耗时没有测量依据。截图里 `GPU Frame Time` 的时间列是零，这不代表 GPU 开销为零。

GC Alloc 记录指定标记或帧的托管分配。`PlayerLoop` 的 GC 总分配从 507,826 B 降到 364,023 B，减少 28.3%，分配次数从 4,182 降到 3,302。这个总量同时包含网络、日志和其他路径的分配，不能全部归因到平台。

对象数和常驻内存用 Memory Profiler 核对，区分源层级剥离与缓存保留。平台启动耗时、查询与破坏操作的耗时、平台资产自身的显存占用都没有查到，现有测试不涉及这些范围。

### 4.4 单个平台的资源计数

`RenderedTriangleCount` 是当前登记表面的三角形数之和，生成时按 `mesh.GetIndexCount(0) / 3` 记录（`VoxelPlatformMeshBuilder.cs:174`），加载烘焙数据时累加序列化的 `Triangles`（`:79`），移除分块时回减（`:255`）。六个平台当前合计 49,584。

`SurfaceRendererCount` 是当前登记的材质表面数，生成时加一（`:175`），移除时减一（`:256`）。六个平台当前合计 984。

`CollisionColliderCount` 是当前登记的分块 MeshCollider 数（`VoxelPlatformCollisionBuilder.cs:30`）。六个平台当前合计 264。

这三个计数覆盖平台全部登记分块，独立排除区、碎块和其他对象不在此列。它们不经过摄像机剔除，所以和每帧的 Batches、Tris 口径不同；平台的表面对象数要和 Statistics 的 Batches 对照，还要加上场景其他对象和可见性。

## 5. 编辑与烘焙

### 5.1 编辑入口

| 对象 | 操作 |
|---|---|
| 独立方块区 | 编辑 `CenterDisk` 下的 Cube 容器，使 Intact 与 Fragments 一起变换；保留祖先节点上的排除标记 |
| Prefab 平台 | 编辑并保存配对的 `_Authoring.prefab`，执行组件菜单 `Bake Platform Surface`，结果写入配对运行 Prefab |
| 场景独立烘焙平台 | 在平台根下放置全部参与合并的源布局，执行组件烘焙并保存场景；编辑源单独保留 |
| 场景批量烘焙 | 执行 `My_3DProject/Platform/Bake Active Scene Surfaces`，入口处理有合格源对象的平台并保存场景 |

烘焙整体替换平台的方块与分块记录，因此输入应包含该平台全部合并源布局。直接烘焙场景中的 Prefab 实例时，入口先解包平台实例；Prefab 资产入口读取已保存的编辑源。

移动或旋转平台根时，局部数据和生成子对象一同变换；修改单块布局、资源引用、分块尺度或位置精度时，通过完整源布局重新烘焙。`CombinedSurface` 和 `CombinedCollision` 的位置由生成流程维护。

依据：[Prefab 与场景入口](../Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs#L15)、[编辑源读取](../Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs#L61)、[整体记录生成](../Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformBaking.cs#L20)。

### 5.2 输入与保存规则

采集对象是名为 `Intact` 的 MeshFilter，要求网格可读、单子网格、单有效材质、未使用烘焙光照，并处于排除标记范围外。排除区域继续使用独立方块的渲染、碰撞和交互。

烘焙根据成功采集名单剥离源完整块及其专属碎块层级，并清理空分组；共用容器中的其他几何、Renderer 和排除区保留。方块与分块记录写入组件，生成 Mesh 写入第 3.1 节的资产目录。

`Rebuild Platform Surface` 从源布局生成预览；无源的烘焙平台通过该入口重新加载初始烘焙状态。`Bake Platform Surface` 在编辑模式生成并保存成品，修改后以此入口更新运行资源。

依据：[统一输入筛选](../Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs)、[保存与剥离](../Assets/Core/Scripts/VoxelPlatform/Baking/Editor/VoxelPlatformRendererBaker.cs#L103)、[重建分支](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRuntime.cs#L63)。

## 6. 破坏接口与碎块约定

### 6.1 调用入口与坐标

攻击入口通过 `VoxelPlatformDestruction.RequiredInstance` 访问，同步返回只读值类型 `AttackResult`。各客户端与服务器使用一致的平台 ID。

| 入口 | 输入与结算 |
|---|---|
| `DestroyFromAim(aimSource, playerRoot)` | 使用本地配置，从相机位置沿朝向发射射线，检测长度为相机到角色距离加攻击距离 |
| `DestroyFromRay(ray, maxDistance, layerMask, ignoredRoot, radius)` | 使用显式射线参数，过滤角色层级和碎块层，选择最近有效平台命中，按命中方块的位置键换算中心后结算 |
| `DestroyAt(platformLocalPosition, radius, platformId)` | 按 ID 找平台，将输入的平台局部位置变换为世界破坏中心；结果里的位置键由该坐标量化得到 |
| `DestroyAtKey(platformLocalBlockKey, radius, platformId)` | 按 ID 找平台，把位置键换算成平台局部中心再变换为世界破坏中心；网络请求使用这个入口 |
| `DestroyInRegions(regions, collisionDuration)` | 将 Collider 标记转换为体积，对登记平台内与体积重叠的候选结算，返回实际破坏数 |
| `platform.SetBlockActive(localPosition, active)` | 按平台局部方块中心执行单块破坏或恢复，返回是否找到目标 |

三个攻击入口的半径均为世界 XZ 水平半径，跨高度筛选方块中心；区域入口使用标记体积范围。`AttackResult` 中的 `HitPoint` 与 `BlockCenter` 分别保存世界命中点与破坏中心，`PlatformLocalPosition` 保存命中点的平台局部位置，`PlatformLocalBlockKey` 保存命中方块的位置键。网络载荷只带位置键，远端用 `DestroyAtKey` 复算，不再传浮点中心。`PlatformId`、`Radius` 和 `DestroyedBlockCount` 保存本次平台、有效半径与破坏数。射线无有效命中时，两个世界位置为空，平台 ID 与破坏数为零。

```csharp
using Core.Scripts.VoxelPlatform.Destruction;

AttackResult result = VoxelPlatformDestruction.RequiredInstance.DestroyFromAim(
    aimSource, playerRoot);

int destroyed = VoxelPlatformDestruction.RequiredInstance.DestroyInRegions(
    regions, collisionDuration);

bool restored = platform.SetBlockActive(localBlockCenter, true);
```

`VoxelPlatformDestructionTrigger` 将物理触发接到区域入口；`regions` 留空时收集子碰撞体，再回退到自身碰撞体。它同时承担开局事件、平台刚体与围栏行为，配置以当前组件字段为准。

依据：[攻击与区域入口](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs#L142)、[结果结构](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestruction.cs#L345)、[单块接口](../Assets/Core/Scripts/VoxelPlatform/VoxelPlatformRenderer.cs#L120)、[区域触发器](../Assets/Core/Scripts/VoxelPlatform/Destruction/VoxelPlatformDestructionTrigger.cs#L59)。

### 6.2 碎块 Prefab 与回收

`Assets/Core/Prefabs/MinecraftClassic/` 中的 `Cube_<材质名>` 包含 Intact 和 Fragments；配对的 `Fragments_<材质名>.prefab` 保留 Cube 容器、Fragments 节点和预切片，预切片带网格、Renderer 与凸 MeshCollider。采集时将碎块来源解析为纯碎块 Prefab，配对资源缺失时沿用原 Cube。

平台取得实例后，先按保存的 Cube 容器矩阵摆位，绑定回收入口和本次碰撞时长，再启用 Fragments。`FragmentBurst.OnEnable` 读取已就位的变换，恢复切片并取得或创建刚体后施力；寿命结束通过绑定的回收入口交还实例。实例池和运动状态的保存方式见第 3.3 节。

| 调用参数 | 碎块碰撞行为 |
|---|---|
| 省略 `collisionDuration` | 先关闭碰撞，经过 Prefab 的 `escapeTime` 后恢复 |
| 显式传入 `collisionDuration` | 生成时有碰撞，到指定时长后关闭 |

碰撞时长覆盖由现有 `FragmentBurst` 接收。自定义碎块表现脚本使用相同的启用、复位和回收约定，并自行接收时长参数。碎块实例递归设置为配置的碎块层，攻击射线按该层掩码过滤；改变方块的碎块来源或容器变换时，通过源布局更新烘焙记录。

依据：[纯碎块来源解析](../Assets/Core/Scripts/VoxelPlatform/Baking/VoxelPlatformSourceSync.cs#L211)、[实例装配与归还](../Assets/Core/Scripts/VoxelPlatform/Fragments/VoxelPlatformFragments.cs#L40)、[运动、计时与回收](../Assets/Core/Scripts/VoxelPlatform/Fragments/FragmentBurst.cs#L39)。
