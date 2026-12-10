using System.Collections.Generic;
using Core.Scripts.VoxelPlatform.Data;
using Core.Scripts.VoxelPlatform.Rendering;
using UnityEngine;
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
#endif

namespace Core.Scripts.VoxelPlatform.Baking
{
    /// <summary>维护编辑布局的源方块状态，并把它同步到运行索引。</summary>
    /// <remarks>
    /// 编辑布局是平台层级里保留源组件的那份方块集合，方块的初始启停、局部矩阵和渲染配置只从源组件读取。
    /// 菜单重建、烘焙和检测到布局移动时都由这里重新采集；运行期只检查已登记方块的启停与移动，不遍历整棵层级。
    /// 采集把源渲染关闭，显示交给合并表面；清除运行状态时按采集前的原值恢复。
    /// 网格合并、分块碰撞与烘焙落盘分别由网格构建器、碰撞构建器和烘焙入口负责。
    /// </remarks>
    public class VoxelPlatformSourceSync
    {
        // 平台根变换：采集范围限定在它的层级内，平台局部空间也取自它。
        private readonly Transform platformRoot;
        // 采集结果的登记目标，运行期查询与重建都从这张表出发。
        private readonly VoxelPlatformBlockTable blocks;
        // 启停变化按分块归并，由运行时统一重建受影响的表面与碰撞。
        private readonly VoxelPlatformChunkUpdates chunkUpdates;
        // 启停同步复用同一缓冲，轮询不再分配临时列表。
        private readonly List<VoxelPlatformBlock> changedBlocks = new();
        // 轮询期间的平台逆矩阵与移动标记，由回调逐块写回，避免每轮生成闭包。
        private Matrix4x4 pollWorldToLocal;
        private bool pollMoved;

        /// <summary>当前索引是否来自保留源组件的编辑布局。</summary>
        public bool HasSourceBlocks { get; private set; }

        /// <summary>绑定平台、运行方块表与分块更新器。</summary>
        /// <param name="platformRoot">平台根变换，采集范围限定在它的层级内。</param>
        /// <param name="blocks">接收采集结果的运行方块表。</param>
        /// <param name="chunkUpdates">启停变化时登记待重建分块的归并器。</param>
        public VoxelPlatformSourceSync(Transform platformRoot, VoxelPlatformBlockTable blocks,
            VoxelPlatformChunkUpdates chunkUpdates)
        {
            this.platformRoot = platformRoot;
            this.blocks = blocks;
            this.chunkUpdates = chunkUpdates;
        }

        /// <summary>从保留源组件的编辑布局重新收集并登记方块。</summary>
        /// <remarks>平台层级内每个通过统一条件的源方块登记一条方块记录，记录局部矩阵、落格与分块，
        /// 并把碎块来源、渲染配置与源引用登记到方块表的附属表；采集同时关闭源渲染，避免源 Cube 与合并表面重复绘制。</remarks>
        public void IndexSourceBlocks()
        {
            HasSourceBlocks = false;
            // 平台变换只取一次逆，每块矩阵都在平台局部空间里计算。
            Matrix4x4 worldToLocal = platformRoot.worldToLocalMatrix;
            // 包含未激活对象：布局里预先关闭的方块也是初始状态的一部分，漏采后运行期无法恢复。
            foreach (MeshFilter filter in platformRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!TryGetSourceRenderer(filter, out MeshRenderer renderer)) continue;

                Matrix4x4 matrix = worldToLocal * filter.transform.localToWorldMatrix;
                Transform fragmentContainer = FindContainer(filter.transform);
                // 格键取网格包围盒中心，源 Cube 的轴心不在几何中心时也能落进正确的格子。
                Vector3 center = matrix.MultiplyPoint3x4(filter.sharedMesh.bounds.center);
                Vector3Int position = VoxelPlatformGeometry.PositionKeyOf(center);
                // 源对象引用只在编辑布局里有效，烘焙时会被丢掉。
                var source = new VoxelPlatformSourceBinding
                {
                    Renderer = renderer,
                    Transform = filter.transform,
                    Object = filter.gameObject,
                    // 记下原始开关，退出预览时按原样恢复。
                    OriginalForceOff = renderer.forceRenderingOff
                };
                // 碎块实例使用 Cube 容器变换，避免再次叠加 Intact 的局部偏移。
                var fragment = new VoxelPlatformFragmentSpec
                {
                    FragmentPrefab = FindPrefab(filter.transform),
                    FragmentMatrix = fragmentContainer
                        ? worldToLocal * fragmentContainer.localToWorldMatrix
                        : matrix
                };
                var settings = new VoxelPlatformRenderSettings
                {
                    Layer = filter.gameObject.layer,
                    ShadowCastingMode = renderer.shadowCastingMode,
                    ReceiveShadows = renderer.receiveShadows,
                    LightProbeUsage = renderer.lightProbeUsage,
                    ReflectionProbeUsage = renderer.reflectionProbeUsage,
                    RenderingLayerMask = renderer.renderingLayerMask,
                    AllowOcclusionWhenDynamic = renderer.allowOcclusionWhenDynamic
                };
                var block = new VoxelPlatformBlock
                {
                    Position = position,
                    Chunk = VoxelPlatformGeometry.ChunkOfPosition(position),
                    Occludes = VoxelPlatformGeometry.IsUnitCube(filter.sharedMesh, matrix),
                    Mesh = filter.sharedMesh,
                    Material = renderer.sharedMaterial,
                    Matrix = matrix
                };
                // 源组件的当前启停就是初始显示状态。
                block.Active = IsSourceBlockActive(source);
                blocks.Index(block);
                blocks.SetSource(position, source);
                blocks.SetFragments(position, fragment);
                blocks.SetRenderSettings(block.Material, settings);
                HasSourceBlocks = true;
                // 源 Cube 与合并表面同时绘制会重影，收集后立即关掉源渲染。
                source.Renderer.forceRenderingOff = true;
                // 清掉初始变更标记，避免下一次轮询把首次收集当成方块被移动。
                source.Transform.hasChanged = false;
            }
        }

        /// <summary>编辑布局是否保留符合采集条件的源方块。</summary>
        /// <param name="platformRoot">平台根变换，检查范围限定在它的层级内。</param>
        /// <returns>至少存在一个通过统一条件的源方块时为 true。</returns>
        public static bool HasSourceGeometry(Transform platformRoot)
        {
            // 源对象全部跳过时使用已有烘焙结果，保留对象继续走自身的渲染与碰撞。
            foreach (MeshFilter filter in platformRoot.GetComponentsInChildren<MeshFilter>(true))
                if (TryGetSourceRenderer(filter, out _)) return true;
            return false;
        }

        /// <summary>按统一的网格与材质条件识别源方块，并取得对应渲染组件。</summary>
        /// <remarks>条件来自合并表面的约定：一块一个材质、网格可读以便生成可见面变体、不参与光照烘焙。
        /// 排除标记内的对象保留自身的渲染与碰撞，不参与合并。</remarks>
        /// <param name="filter">平台层级内扫描到的网格对象。</param>
        /// <param name="renderer">通过条件时对应的渲染组件，不通过时为空。</param>
        /// <returns>该对象是否作为源方块参与采集与合并。</returns>
        public static bool TryGetSourceRenderer(MeshFilter filter, out MeshRenderer renderer)
        {
            renderer = null;
            // 独立编辑区使用自己的 renderer 和 Collider，外围合批不接管它的状态。
            if (filter.name != "Intact" ||
                filter.GetComponentInParent<VoxelPlatformBakeExclusion>(true)) return false;
            // 生成剔除变体要读取顶点与三角形，不可读的源网格直接跳过。
            if (!filter.sharedMesh || !filter.sharedMesh.isReadable) return false;
            renderer = filter.GetComponent<MeshRenderer>();
            // 当前合并约定是一块一个材质，烘焙光照对象交由原有渲染流程处理。
            return renderer && filter.sharedMesh.subMeshCount == 1 &&
                renderer.sharedMaterials.Length == 1 && renderer.sharedMaterial &&
                renderer.lightmapIndex < 0;
        }

        /// <summary>同步源方块的启停与移动；返回 true 表示需要整体重建。</summary>
        /// <remarks>只检查已登记方块，不遍历层级。启停变化按分块归并后就地重建；
        /// 源方块被移动时落格记录失效，只能整体重建。</remarks>
        /// <returns>true 表示有方块的局部矩阵发生变化，运行状态需要整体重建；
        /// false 表示启停变化已就地应用，或这一轮没有变化。</returns>
        public bool PollAndApply()
        {
            // 脏分块每轮重新累积，上一轮的结果不能带进来。
            chunkUpdates.Clear();
            changedBlocks.Clear();
            // 平台矩阵在循环外求一次逆，避免对每个方块重复计算。
            pollWorldToLocal = platformRoot.worldToLocalMatrix;
            pollMoved = false;
            blocks.ForEachBlock(VisitBlockDuringPoll);

            // 整体重建会清空区块表，必须等遍历结束再交给调用方执行。
            if (pollMoved) return true;

            // 没有任何方块变化时跳过占据重建和分块刷新，轮询开销只剩一次遍历。
            if (changedBlocks.Count == 0) return false;
            for (int index = 0; index < changedBlocks.Count; index++)
                blocks.UpdateOccupancyForBlock(changedBlocks[index]);
            chunkUpdates.Flush();
            return false;
        }

        // 轮询单个方块：同步启停状态，矩阵变化时标记需要整体重建。
        private void VisitBlockDuringPoll(VoxelPlatformBlock block)
        {
            if (pollMoved) return;
            // 轮询只处理采集阶段登记过源绑定的方块。
            if (!blocks.TryGetSource(block.Position, out VoxelPlatformSourceBinding source)) return;
            if (source.Transform && source.Transform.hasChanged)
            {
                source.Transform.hasChanged = false;
                // 矩阵变化说明源方块被移动，记录里的落格已经失效，只能整体重建。
                if (pollWorldToLocal * source.Transform.localToWorldMatrix != block.Matrix)
                {
                    pollMoved = true;
                    return;
                }
            }

            // Inspector 中的启停和父级开关只能通过源组件读取，轮询后同步到运行记录。
            bool active = IsSourceBlockActive(source);
            if (active == block.Active) return;
            block.Active = active;
            changedBlocks.Add(block);
            chunkUpdates.Mark(block);
        }

        /// <summary>恢复源渲染状态并清除源布局标记。</summary>
        /// <remarks>恢复依赖方块表里的源组件引用，必须在方块表清空之前调用。</remarks>
        public void Reset()
        {
            // 恢复源渲染状态，编辑视图才能重新显示被合并表面顶替的源 Cube。
            // 恢复要用到源引用，这一步必须排在区块表清空之前。
            foreach (KeyValuePair<Vector3Int, VoxelPlatformSourceBinding> entry in blocks.Sources)
                RestoreSourceRendering(entry.Value);
            HasSourceBlocks = false;
        }

        /// <summary>按采集前的原值恢复单个方块的源渲染开关。</summary>
        /// <param name="source">源绑定记录；没有渲染组件时跳过。</param>
        private static void RestoreSourceRendering(VoxelPlatformSourceBinding source)
        {
            if (source.Renderer) source.Renderer.forceRenderingOff = source.OriginalForceOff;
        }

        /// <summary>编辑期以源组件的启停作为唯一真相；原本就关闭的渲染不参与显示。</summary>
        /// <param name="source">采集阶段登记的源绑定记录。</param>
        /// <returns>该方块在布局中处于显示状态时为 true。</returns>
        private static bool IsSourceBlockActive(VoxelPlatformSourceBinding source)
        {
            return source.Object && source.Renderer && source.Object.activeInHierarchy &&
                source.Renderer.enabled && !source.OriginalForceOff;
        }

        /// <summary>取方块对应的碎块来源 Prefab。</summary>
        /// <remarks>编辑器里先取 Cube 的原始资源对象，再换成同目录的纯碎块 Prefab，
        /// 剥离源层级后记录里的引用仍然有效。</remarks>
        /// <param name="intact">源方块的 Intact 变换。</param>
        /// <returns>可碎方块的碎块 Prefab；不可碎方块返回空。</returns>
        private static GameObject FindPrefab(Transform intact)
        {
            Transform container = FindContainer(intact);
            if (!container) return null;
            GameObject source = container.gameObject;
#if UNITY_EDITOR
            // 指向原始 Cube 资源，避免平台剥离源层级后留下失效的场景对象引用。
            GameObject prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(source);
            if (prefab) return PureFragmentPrefab(prefab);
#endif
            return source;
        }

        /// <summary>取带 Fragments 子节点的 Cube 容器。</summary>
        /// <remarks>父级不挂 Fragments 子节点说明这块 Cube 不可碎，返回空让上层退回整块矩阵。</remarks>
        /// <param name="intact">源方块的 Intact 变换。</param>
        /// <returns>可碎方块的 Cube 容器；不可碎方块返回空。</returns>
        private static Transform FindContainer(Transform intact)
        {
            Transform container = intact ? intact.parent : null;
            return container && container.Find("Fragments") ? container : null;
        }

#if UNITY_EDITOR
        /// <summary>按命名约定取同目录的纯碎块 Prefab。</summary>
        /// <remarks>烘焙记录指向同目录的纯碎块 Prefab，例如 Cube_stone 对应 Fragments_stone。
        /// 名称不符合 Cube_ 约定或纯碎块 Prefab 缺失时退回原 Cube，旧资源仍能完成烘焙。</remarks>
        /// <param name="cubePrefab">Cube 资源的原始对象。</param>
        /// <returns>对应的纯碎块 Prefab，或原 Cube。</returns>
        private static GameObject PureFragmentPrefab(GameObject cubePrefab)
        {
            string path = AssetDatabase.GetAssetPath(cubePrefab);
            string name = Path.GetFileNameWithoutExtension(path);
            // 不遵循 Cube_ 命名的资源保持原引用，避免把无关 Prefab 当成碎块来源。
            if (!name.StartsWith("Cube_", StringComparison.Ordinal)) return cubePrefab;
            string fragmentPath = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty,
                "Fragments_" + name.Substring("Cube_".Length) + ".prefab");
            GameObject fragmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fragmentPath);
            // 纯碎块 Prefab 缺失时退回原 Cube，旧资源仍可完成烘焙。
            return fragmentPrefab ? fragmentPrefab : cubePrefab;
        }
#endif
    }
}
